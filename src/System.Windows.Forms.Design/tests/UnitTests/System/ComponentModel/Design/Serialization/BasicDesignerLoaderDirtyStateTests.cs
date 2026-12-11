// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.Reflection;
using System.Runtime.ExceptionServices;

namespace System.ComponentModel.Design.Serialization.Tests;

public class BasicDesignerLoaderDirtyStateTests
{
    public enum DesignChange
    {
        PropertyChange,
        Add,
        Remove,
        Rename
    }

    // Loading creates components, but that must not make the document dirty. Once loaded, each kind of
    // user edit (property change, add, remove, rename) announces the intent to modify and marks the loader
    // modified so that the next flush writes the document.
    [WinFormsTheory]
    [InlineData(DesignChange.PropertyChange)]
    [InlineData(DesignChange.Add)]
    [InlineData(DesignChange.Remove)]
    [InlineData(DesignChange.Rename)]
    public void BasicDesignerLoader_ComponentChangeAfterLoad_MarksModified(DesignChange change)
    {
        TestBasicDesignerLoader loader = new();
        using TestDesignSurfaceManager manager = new();
        using DesignSurface surface = manager.CreateDesignSurface();
        LoadSurface(surface, loader);

        Assert.False(loader.IsModified);
        Assert.Equal(0, loader.ModifyingCount);

        ApplyChange(surface, change);

        Assert.True(loader.IsModified);
        Assert.Equal(1, loader.ModifyingCount);
    }

    // The loader announces the intent to modify before a property edit is applied, so source control can
    // veto it. When checkout is canceled the edit is abandoned: the value is unchanged and the document stays
    // clean.
    [WinFormsFact]
    public void BasicDesignerLoader_PropertyChange_CheckoutCanceled_PreventsEditAndStaysUnmodified()
    {
        TestBasicDesignerLoader loader = new();
        using TestDesignSurfaceManager manager = new();
        using DesignSurface surface = manager.CreateDesignSurface();
        LoadSurface(surface, loader);
        loader.ModifyingException = CheckoutException.Canceled;

        ApplyChange(surface, DesignChange.PropertyChange);

        TestComponent child = Assert.IsType<TestComponent>(GetHost(surface).Container.Components["child"]);
        Assert.Null(child.Text);
        Assert.Equal(1, loader.ModifyingCount);
        Assert.False(loader.IsModified);
    }

    // A derived loader can temporarily stop listening to component notifications, for example while it
    // applies changes of its own. While disabled, edits neither raise OnModifying nor dirty the document;
    // re-enabling restores change tracking.
    [WinFormsFact]
    public void BasicDesignerLoader_EnableComponentNotification_DisabledIgnoresChanges()
    {
        TestBasicDesignerLoader loader = new();
        using TestDesignSurfaceManager manager = new();
        using DesignSurface surface = manager.CreateDesignSurface();
        LoadSurface(surface, loader);

        Assert.True(loader.SetComponentNotification(false));
        ApplyChange(surface, DesignChange.PropertyChange);

        Assert.False(loader.IsModified);
        Assert.Equal(0, loader.ModifyingCount);

        Assert.False(loader.SetComponentNotification(true));
        ApplyChange(surface, DesignChange.PropertyChange);

        Assert.True(loader.IsModified);
        Assert.Equal(1, loader.ModifyingCount);
    }

    // Flushing a loader that has never loaded has nothing to write, even when it is marked modified.
    [WinFormsFact]
    public void BasicDesignerLoader_Flush_BeforeLoad_DoesNotCallPerformFlush()
    {
        TestBasicDesignerLoader loader = new()
        {
            IsModified = true
        };

        loader.Flush();

        Assert.Equal(0, loader.FlushCount);
        Assert.True(loader.IsModified);
    }

    // The loader writes lazily: without any changes since the last load or flush, Flush skips the writer.
    [WinFormsFact]
    public void BasicDesignerLoader_Flush_NotModified_DoesNotCallPerformFlush()
    {
        TestBasicDesignerLoader loader = new();
        using TestDesignSurfaceManager manager = new();
        using DesignSurface surface = manager.CreateDesignSurface();
        LoadSurface(surface, loader);

        loader.Flush();

        Assert.Equal(0, loader.FlushCount);
    }

    // After an edit, Flush hands a serialization manager to the derived writer and clears the dirty state,
    // so a second flush without further edits does not write again.
    [WinFormsFact]
    public void BasicDesignerLoader_Flush_Modified_CallsPerformFlushAndClearsModified()
    {
        TestBasicDesignerLoader loader = new();
        using TestDesignSurfaceManager manager = new();
        using DesignSurface surface = manager.CreateDesignSurface();
        LoadSurface(surface, loader);
        ApplyChange(surface, DesignChange.PropertyChange);

        loader.Flush();

        Assert.Equal(1, loader.FlushCount);
        Assert.Same(surface.GetService(typeof(IDesignerSerializationManager)), loader.FlushManager);
        Assert.False(loader.IsModified);

        loader.Flush();

        Assert.Equal(1, loader.FlushCount);
    }

    // If the writer records an error and then throws, the default error report rethrows the last error (the
    // writer's exception) to the caller and the document stays dirty so the changes are not silently lost.
    // The failure does not leave the loader stuck: once the writer succeeds, the next flush saves the edits.
    [WinFormsFact]
    public void BasicDesignerLoader_Flush_PerformFlushThrows_RethrowsLastErrorKeepsModifiedAndAllowsRetry()
    {
        InvalidOperationException flushException = new("Flush failure");
        TestBasicDesignerLoader loader = new()
        {
            FlushAction = (_, serializationManager) =>
            {
                serializationManager.ReportError("Earlier flush error");
                throw flushException;
            }
        };

        using TestDesignSurfaceManager manager = new();
        using DesignSurface surface = manager.CreateDesignSurface();
        LoadSurface(surface, loader);
        ApplyChange(surface, DesignChange.PropertyChange);

        InvalidOperationException thrown = Assert.Throws<InvalidOperationException>(loader.Flush);

        Assert.Same(flushException, thrown);
        Assert.True(loader.IsModified);

        loader.FlushAction = null;
        loader.Flush();

        Assert.Equal(2, loader.FlushCount);
        Assert.False(loader.IsModified);
    }

    // Serialization errors recorded as plain objects rather than exceptions are reported by the default
    // implementation as an InvalidOperationException carrying the error's text.
    [WinFormsFact]
    public void BasicDesignerLoader_Flush_NonExceptionError_DefaultReportThrowsInvalidOperation()
    {
        TestBasicDesignerLoader loader = new()
        {
            FlushAction = (_, serializationManager) => serializationManager.ReportError("Recorded flush error")
        };

        using TestDesignSurfaceManager manager = new();
        using DesignSurface surface = manager.CreateDesignSurface();
        LoadSurface(surface, loader);
        ApplyChange(surface, DesignChange.PropertyChange);

        InvalidOperationException thrown = Assert.Throws<InvalidOperationException>(loader.Flush);

        Assert.Equal("Recorded flush error", thrown.Message);
        Assert.True(loader.IsModified);
    }

    // A loader that reports flush errors itself receives every recorded error, including the exception that
    // aborted the writer, and because the report did not throw the flush is considered complete.
    [WinFormsFact]
    public void BasicDesignerLoader_Flush_OverriddenReport_ReceivesAllErrorsAndClearsModified()
    {
        InvalidOperationException flushException = new("Flush failure");
        TestBasicDesignerLoader loader = new()
        {
            CaptureFlushErrors = true,
            FlushAction = (_, serializationManager) =>
            {
                serializationManager.ReportError("Recorded flush error");
                throw flushException;
            }
        };

        using TestDesignSurfaceManager manager = new();
        using DesignSurface surface = manager.CreateDesignSurface();
        LoadSurface(surface, loader);
        ApplyChange(surface, DesignChange.PropertyChange);

        loader.Flush();

        Assert.Equal(["Recorded flush error", flushException], loader.ReportedErrors);
        Assert.False(loader.IsModified);
    }

    // A checkout failure has already been shown to the user, so it propagates without going through the
    // flush error report and the document stays dirty.
    [WinFormsFact]
    public void BasicDesignerLoader_Flush_CheckoutException_PropagatesWithoutReportAndKeepsModified()
    {
        CheckoutException checkoutException = new("Checkout failure");
        TestBasicDesignerLoader loader = new()
        {
            CaptureFlushErrors = true,
            FlushAction = (_, _) => throw checkoutException
        };

        using TestDesignSurfaceManager manager = new();
        using DesignSurface surface = manager.CreateDesignSurface();
        LoadSurface(surface, loader);
        ApplyChange(surface, DesignChange.PropertyChange);

        CheckoutException thrown = Assert.Throws<CheckoutException>(loader.Flush);

        Assert.Same(checkoutException, thrown);
        Assert.Null(loader.ReportedErrors);
        Assert.True(loader.IsModified);
    }

    // A flush requested while a flush is already writing is ignored rather than recursing into the writer.
    [WinFormsFact]
    public void BasicDesignerLoader_Flush_Reentrant_IsIgnored()
    {
        TestBasicDesignerLoader loader = new()
        {
            FlushAction = (testLoader, _) => testLoader.Flush()
        };

        using TestDesignSurfaceManager manager = new();
        using DesignSurface surface = manager.CreateDesignSurface();
        LoadSurface(surface, loader);
        ApplyChange(surface, DesignChange.PropertyChange);

        loader.Flush();

        Assert.Equal(1, loader.FlushCount);
        Assert.False(loader.IsModified);
    }

    // Without a root component there is no document to write: removing the root dirties the loader, but
    // Flush skips the writer and still clears the dirty state.
    [WinFormsFact]
    public void BasicDesignerLoader_Flush_RootComponentRemoved_SkipsPerformFlushAndClearsModified()
    {
        TestBasicDesignerLoader loader = new();
        using TestDesignSurfaceManager manager = new();
        using DesignSurface surface = manager.CreateDesignSurface();
        LoadSurface(surface, loader);
        IDesignerHost host = GetHost(surface);
        host.Container.Remove(host.RootComponent);

        Assert.Null(host.RootComponent);
        Assert.True(loader.IsModified);

        loader.Flush();

        Assert.Equal(0, loader.FlushCount);
        Assert.False(loader.IsModified);
    }

    // On the active document a reload request does not run immediately; it waits for application idle.
    // At idle the loader asks whether a reload is needed, flushes pending edits, unloads and loads again.
    [WinFormsFact]
    public void BasicDesignerLoader_Reload_Default_RunsAtIdleWithFlushBeforeUnload()
    {
        TestBasicDesignerLoader loader = new();
        using TestDesignSurfaceManager manager = new();
        using DesignSurface surface = manager.CreateDesignSurface();
        LoadActiveSurface(manager, surface, loader);
        ApplyChange(surface, DesignChange.PropertyChange);
        loader.Calls.Clear();

        loader.RequestReload();

        Assert.True(loader.IsReloadPending);
        Assert.Empty(loader.Calls);

        Application.RaiseIdle(EventArgs.Empty);

        Assert.Equal(["IsReloadNeeded", "PerformFlush", "OnBeginUnload", "PerformLoad"], loader.Calls);
        Assert.False(loader.IsReloadPending);
        Assert.False(loader.IsModified);
        Assert.True(surface.IsLoaded);
        Assert.Empty(surface.LoadErrors);
    }

    // If saving pending edits fails at idle, the reload stops before unloading: the error reaches the caller,
    // the current document stays loaded and dirty, and no reload remains scheduled.
    [WinFormsFact]
    public void BasicDesignerLoader_Reload_FlushFailsAtIdle_PropagatesAndKeepsDocumentLoaded()
    {
        InvalidOperationException flushException = new("Flush failure");
        TestBasicDesignerLoader loader = new()
        {
            FlushAction = (_, _) => throw flushException
        };

        using TestDesignSurfaceManager manager = new();
        using DesignSurface surface = manager.CreateDesignSurface();
        LoadActiveSurface(manager, surface, loader);
        ApplyChange(surface, DesignChange.PropertyChange);
        IComponent root = GetHost(surface).RootComponent;
        loader.Calls.Clear();

        loader.RequestReload();
        InvalidOperationException thrown = Assert.Throws<InvalidOperationException>(() => Application.RaiseIdle(EventArgs.Empty));

        Assert.Same(flushException, thrown);
        Assert.Equal(["IsReloadNeeded", "PerformFlush"], loader.Calls);
        Assert.Same(root, GetHost(surface).RootComponent);
        Assert.True(surface.IsLoaded);
        Assert.True(loader.IsModified);
        Assert.False(loader.IsReloadPending);
    }

    // When the derived loader reports that the underlying document did not change, an unforced reload is
    // dropped at idle without flushing or unloading.
    [WinFormsFact]
    public void BasicDesignerLoader_Reload_NotNeeded_SkipsFlushAndReload()
    {
        TestBasicDesignerLoader loader = new()
        {
            ReloadNeeded = false
        };

        using TestDesignSurfaceManager manager = new();
        using DesignSurface surface = manager.CreateDesignSurface();
        LoadActiveSurface(manager, surface, loader);
        ApplyChange(surface, DesignChange.PropertyChange);
        loader.Calls.Clear();

        loader.RequestReload();
        Application.RaiseIdle(EventArgs.Empty);

        Assert.Equal(["IsReloadNeeded"], loader.Calls);
        Assert.False(loader.IsReloadPending);
        Assert.True(loader.IsModified);
    }

    // A forced reload does not consult the derived loader and reloads even if it says nothing changed.
    [WinFormsFact]
    public void BasicDesignerLoader_Reload_Force_ReloadsWithoutCheckingIfNeeded()
    {
        TestBasicDesignerLoader loader = new()
        {
            ReloadNeeded = false
        };

        using TestDesignSurfaceManager manager = new();
        using DesignSurface surface = manager.CreateDesignSurface();
        LoadActiveSurface(manager, surface, loader);
        loader.Calls.Clear();

        loader.RequestReload(force: true);
        Application.RaiseIdle(EventArgs.Empty);

        Assert.Equal(["OnBeginUnload", "PerformLoad"], loader.Calls);
    }

    // With the no-flush option pending designer edits are abandoned: the writer is never called before the
    // document is unloaded and reloaded.
    [WinFormsFact]
    public void BasicDesignerLoader_Reload_NoFlush_ReloadsWithoutWritingChanges()
    {
        TestBasicDesignerLoader loader = new();
        using TestDesignSurfaceManager manager = new();
        using DesignSurface surface = manager.CreateDesignSurface();
        LoadActiveSurface(manager, surface, loader);
        ApplyChange(surface, DesignChange.PropertyChange);
        loader.Calls.Clear();

        loader.RequestReload(noFlush: true);
        Application.RaiseIdle(EventArgs.Empty);

        Assert.Equal(["IsReloadNeeded", "OnBeginUnload", "PerformLoad"], loader.Calls);
        Assert.Equal(0, loader.FlushCount);
    }

    // Several reload requests before idle collapse into a single reload, and the most recent request's
    // options win: here the later forced, no-flush request overrides the earlier default one.
    [WinFormsFact]
    public void BasicDesignerLoader_Reload_RepeatedBeforeIdle_ReloadsOnceWithLatestOptions()
    {
        TestBasicDesignerLoader loader = new()
        {
            ReloadNeeded = false
        };

        using TestDesignSurfaceManager manager = new();
        using DesignSurface surface = manager.CreateDesignSurface();
        LoadActiveSurface(manager, surface, loader);
        ApplyChange(surface, DesignChange.PropertyChange);
        loader.Calls.Clear();

        loader.RequestReload();
        loader.RequestReload(force: true, noFlush: true);
        Application.RaiseIdle(EventArgs.Empty);

        Assert.Equal(["OnBeginUnload", "PerformLoad"], loader.Calls);
        Assert.False(loader.IsReloadPending);
    }

    // A reload requested while the loader is writing the document is ignored, so a flush can never trigger
    // a reload of the document it is writing.
    [WinFormsFact]
    public void BasicDesignerLoader_Reload_DuringFlush_IsIgnored()
    {
        TestBasicDesignerLoader loader = new()
        {
            FlushAction = (testLoader, _) => testLoader.RequestReload(force: true)
        };

        using TestDesignSurfaceManager manager = new();
        using DesignSurface surface = manager.CreateDesignSurface();
        LoadActiveSurface(manager, surface, loader);
        ApplyChange(surface, DesignChange.PropertyChange);

        loader.Flush();

        Assert.False(loader.IsReloadPending);
        loader.Calls.Clear();
        Application.RaiseIdle(EventArgs.Empty);

        Assert.Empty(loader.Calls);
    }

    // A document that is not active defers the reload until it is activated instead of scheduling it at idle.
    // Activation then schedules the reload with the originally requested options.
    [WinFormsFact]
    public void BasicDesignerLoader_Reload_InactiveDocument_DefersUntilActivatedWithOptions()
    {
        TestBasicDesignerLoader loader = new()
        {
            ReloadNeeded = false
        };

        using TestDesignSurfaceManager manager = new();
        using DesignSurface surface = manager.CreateDesignSurface();
        LoadSurface(surface, loader);
        ApplyChange(surface, DesignChange.PropertyChange);
        loader.Calls.Clear();

        loader.RequestReload(force: true, noFlush: true);
        Application.RaiseIdle(EventArgs.Empty);

        Assert.False(loader.IsReloadPending);
        Assert.Empty(loader.Calls);

        manager.ActiveDesignSurface = surface;

        Assert.True(loader.IsReloadPending);

        Application.RaiseIdle(EventArgs.Empty);

        Assert.Equal(["OnBeginUnload", "PerformLoad"], loader.Calls);
        Assert.Equal(0, loader.FlushCount);
    }

    // The modify-on-error option also survives deferral: a failing reload requested while the document was
    // inactive still marks the document dirty once activation lets it run.
    [WinFormsFact]
    public void BasicDesignerLoader_Reload_InactiveDocumentModifyOnError_AppliedAfterActivation()
    {
        InvalidOperationException loadException = new("Load failure");
        TestBasicDesignerLoader loader = new();
        using TestDesignSurfaceManager manager = new();
        using DesignSurface surface = manager.CreateDesignSurface();
        LoadSurface(surface, loader);
        loader.LoadException = loadException;

        loader.RequestReload(force: true, modifyOnError: true);
        Application.RaiseIdle(EventArgs.Empty);

        Assert.Equal(0, loader.ModifyingCount);
        Assert.False(loader.IsModified);

        manager.ActiveDesignSurface = surface;
        Application.RaiseIdle(EventArgs.Empty);

        Assert.Same(loadException, Assert.Single(surface.LoadErrors.Cast<object>()));
        Assert.Equal(1, loader.ModifyingCount);
        Assert.True(loader.IsModified);
    }

    // Switching away from an active document is remembered by the loader itself: a reload requested after
    // the document was deactivated is deferred rather than scheduled, and runs only once it is activated again.
    [WinFormsFact]
    public void BasicDesignerLoader_Reload_AfterDeactivation_DefersUntilReactivated()
    {
        TestBasicDesignerLoader loader = new();
        using TestDesignSurfaceManager manager = new();
        using DesignSurface surface = manager.CreateDesignSurface();
        using DesignSurface otherSurface = manager.CreateDesignSurface();
        LoadSurface(otherSurface, new TestBasicDesignerLoader());
        LoadActiveSurface(manager, surface, loader);
        manager.ActiveDesignSurface = otherSurface;
        loader.Calls.Clear();

        loader.RequestReload(force: true);

        Assert.False(loader.IsReloadPending);

        manager.ActiveDesignSurface = surface;

        Assert.True(loader.IsReloadPending);

        Application.RaiseIdle(EventArgs.Empty);

        Assert.Equal(["OnBeginUnload", "PerformLoad"], loader.Calls);
    }

    // If the document loses activation after a reload was scheduled, the idle handler does not reload a
    // document the user is no longer looking at; the reload runs after the document is activated again.
    [WinFormsFact]
    public void BasicDesignerLoader_Reload_DeactivatedBeforeIdle_ReloadsAfterReactivation()
    {
        TestBasicDesignerLoader loader = new();
        using TestDesignSurfaceManager manager = new();
        using DesignSurface surface = manager.CreateDesignSurface();
        using DesignSurface otherSurface = manager.CreateDesignSurface();
        LoadSurface(otherSurface, new TestBasicDesignerLoader());
        LoadActiveSurface(manager, surface, loader);
        loader.Calls.Clear();

        loader.RequestReload(force: true);
        manager.ActiveDesignSurface = otherSurface;
        Application.RaiseIdle(EventArgs.Empty);

        Assert.False(loader.IsReloadPending);
        Assert.Empty(loader.Calls);

        manager.ActiveDesignSurface = surface;
        Application.RaiseIdle(EventArgs.Empty);

        Assert.Equal(["OnBeginUnload", "PerformLoad"], loader.Calls);
    }

    // When a reload fails, the modify-on-error option marks the document dirty (after announcing the intent
    // to modify) so the broken document is regenerated; without the option the failure leaves it clean.
    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void BasicDesignerLoader_Reload_FailedLoad_ModifyOnErrorControlsModified(bool modifyOnError)
    {
        InvalidOperationException loadException = new("Load failure");
        TestBasicDesignerLoader loader = new();
        using TestDesignSurfaceManager manager = new();
        using DesignSurface surface = manager.CreateDesignSurface();
        LoadActiveSurface(manager, surface, loader);
        loader.LoadException = loadException;

        loader.RequestReload(force: true, modifyOnError: modifyOnError);
        Application.RaiseIdle(EventArgs.Empty);

        Assert.Same(loadException, Assert.Single(surface.LoadErrors.Cast<object>()));
        Assert.Equal(modifyOnError, loader.IsModified);
        Assert.Equal(modifyOnError ? 1 : 0, loader.ModifyingCount);
    }

    // Marking a failed reload as modified is only a hint: if source control checkout is canceled while
    // announcing the modification, the cancellation is swallowed and the document stays clean.
    [WinFormsFact]
    public void BasicDesignerLoader_Reload_FailedLoadModifyOnErrorCheckoutCanceled_StaysUnmodified()
    {
        TestBasicDesignerLoader loader = new();
        using TestDesignSurfaceManager manager = new();
        using DesignSurface surface = manager.CreateDesignSurface();
        LoadActiveSurface(manager, surface, loader);
        loader.LoadException = new InvalidOperationException("Load failure");
        loader.ModifyingException = CheckoutException.Canceled;

        loader.RequestReload(force: true, modifyOnError: true);
        Application.RaiseIdle(EventArgs.Empty);

        Assert.Single(surface.LoadErrors.Cast<object>());
        Assert.Equal(1, loader.ModifyingCount);
        Assert.False(loader.IsModified);
    }

    // Other parties can ask for a reload through IDesignerLoaderService. The request is refused while a load
    // is in progress, and otherwise accepted as a forced reload that skips the "is reload needed" check but
    // still saves pending edits before unloading.
    [WinFormsFact]
    public void BasicDesignerLoader_LoaderServiceReload_RefusedWhileLoadingAndForcedOtherwise()
    {
        TestBasicDesignerLoader loader = new()
        {
            ReloadNeeded = false
        };

        using TestDesignSurfaceManager manager = new();
        using DesignSurface surface = manager.CreateDesignSurface();
        LoadActiveSurface(manager, surface, loader);

        Assert.False(Assert.Single(loader.ServiceReloadResultsDuringLoad));

        IDesignerLoaderService loaderService = Assert.IsAssignableFrom<IDesignerLoaderService>(surface.GetService(typeof(IDesignerLoaderService)));
        Assert.Same(loader, loaderService);
        ApplyChange(surface, DesignChange.PropertyChange);
        loader.Calls.Clear();

        Assert.True(loaderService.Reload());
        Assert.True(loader.IsReloadPending);

        Application.RaiseIdle(EventArgs.Empty);

        Assert.Equal(["PerformFlush", "OnBeginUnload", "PerformLoad"], loader.Calls);
        Assert.Equal(1, loader.FlushCount);
        Assert.False(loader.IsModified);
    }

    // Disposing the loader unloads the document, cancels a reload waiting for idle, stops tracking component
    // changes, removes the loader service, and makes the loader host unavailable.
    [WinFormsFact]
    public void BasicDesignerLoader_Dispose_CancelsPendingReloadAndUnhooksNotifications()
    {
        TestBasicDesignerLoader loader = new();
        using TestDesignSurfaceManager manager = new();
        using DesignSurface surface = manager.CreateDesignSurface();
        LoadActiveSurface(manager, surface, loader);
        loader.RequestReload(force: true);
        loader.Calls.Clear();

        loader.Dispose();

        Assert.Equal(["OnBeginUnload"], loader.Calls);
        Assert.Null(surface.GetService(typeof(IDesignerLoaderService)));
        Assert.Throws<ObjectDisposedException>(() => loader.Host);

        Application.RaiseIdle(EventArgs.Empty);
        ApplyChange(surface, DesignChange.PropertyChange);

        Assert.Equal(["OnBeginUnload"], loader.Calls);
        Assert.False(loader.IsModified);
        Assert.Equal(0, loader.ModifyingCount);
    }

    // A reload deferred until activation is dropped once the loader is disposed: Dispose removes the
    // activation and deactivation handlers it attached to the host, and activating the document afterwards
    // runs nothing.
    [WinFormsFact]
    public void BasicDesignerLoader_Dispose_DeferredReloadNotRunOnActivation()
    {
        TestBasicDesignerLoader loader = new()
        {
            RecordHostEventSubscriptions = true
        };

        using TestDesignSurfaceManager manager = new();
        using DesignSurface surface = manager.CreateDesignSurface();
        LoadSurface(surface, loader);
        List<(string Accessor, Delegate? Handler)> subscriptions = Assert.IsType<List<(string Accessor, Delegate? Handler)>>(loader.HostEventSubscriptions);
        Assert.Equal(["add_Activated", "add_Deactivated"], subscriptions.Select(call => call.Accessor));

        loader.RequestReload(force: true);
        loader.Dispose();
        loader.Calls.Clear();

        Assert.Equal(
            ["add_Activated", "add_Deactivated", "remove_Activated", "remove_Deactivated"],
            subscriptions.Select(call => call.Accessor));

        // Each removal must pass the same handler that was attached, otherwise the loader stays subscribed.
        Assert.NotNull(subscriptions[0].Handler);
        Assert.NotNull(subscriptions[1].Handler);
        Assert.Equal(subscriptions[0].Handler, subscriptions[2].Handler);
        Assert.Equal(subscriptions[1].Handler, subscriptions[3].Handler);

        manager.ActiveDesignSurface = surface;
        Application.RaiseIdle(EventArgs.Empty);

        Assert.False(loader.IsReloadPending);
        Assert.Empty(loader.Calls);
    }

    private static IDesignerHost GetHost(DesignSurface surface) =>
        Assert.IsAssignableFrom<IDesignerHost>(surface.GetService(typeof(IDesignerHost)));

    private static void ApplyChange(DesignSurface surface, DesignChange change)
    {
        IDesignerHost host = GetHost(surface);
        TestComponent child = Assert.IsType<TestComponent>(host.Container.Components["child"]);

        switch (change)
        {
            case DesignChange.PropertyChange:
                TypeDescriptor.GetProperties(child)[nameof(TestComponent.Text)]!.SetValue(child, "Edited");
                break;
            case DesignChange.Add:
                host.CreateComponent(typeof(TestComponent), "added");
                break;
            case DesignChange.Remove:
                host.Container.Remove(child);
                break;
            case DesignChange.Rename:
                child.Site!.Name = "renamed";
                break;
        }
    }

    private static void LoadActiveSurface(DesignSurfaceManager manager, DesignSurface surface, TestBasicDesignerLoader loader)
    {
        LoadSurface(surface, loader);

        // The loader only schedules a reload at idle while its design surface is the active one.
        manager.ActiveDesignSurface = surface;
        Assert.Same(surface, manager.ActiveDesignSurface);
    }

    private static void LoadSurface(DesignSurface surface, TestBasicDesignerLoader loader)
    {
        surface.BeginLoad(loader);

        Assert.True(surface.IsLoaded);
        Assert.Empty(surface.LoadErrors);
        Assert.Equal(["PerformLoad"], loader.Calls);
    }

    private sealed class TestBasicDesignerLoader : BasicDesignerLoader
    {
        public List<string> Calls { get; } = [];

        public int FlushCount { get; private set; }

        public IDesignerSerializationManager? FlushManager { get; private set; }

        public int ModifyingCount { get; private set; }

        public bool ReloadNeeded { get; set; } = true;

        public Exception? LoadException { get; set; }

        public Exception? ModifyingException { get; set; }

        public Action<TestBasicDesignerLoader, IDesignerSerializationManager>? FlushAction { get; set; }

        public bool CaptureFlushErrors { get; set; }

        public List<object>? ReportedErrors { get; private set; }

        public List<bool> ServiceReloadResultsDuringLoad { get; } = [];

        public bool IsModified
        {
            get => Modified;
            set => Modified = value;
        }

        public bool IsReloadPending => ReloadPending;

        public IDesignerLoaderHost Host => LoaderHost;

        public void RequestReload(bool force = false, bool noFlush = false, bool modifyOnError = false)
        {
            ReloadOptions options = ReloadOptions.Default;
            if (force)
            {
                options |= ReloadOptions.Force;
            }

            if (noFlush)
            {
                options |= ReloadOptions.NoFlush;
            }

            if (modifyOnError)
            {
                options |= ReloadOptions.ModifyOnError;
            }

            Reload(options);
        }

        public bool SetComponentNotification(bool enable) => EnableComponentNotification(enable);

        public bool RecordHostEventSubscriptions { get; init; }

        public List<(string Accessor, Delegate? Handler)>? HostEventSubscriptions { get; private set; }

        public override void BeginLoad(IDesignerLoaderHost host)
        {
            if (RecordHostEventSubscriptions)
            {
                IDesignerLoaderHost2 proxy = DispatchProxy.Create<IDesignerLoaderHost2, EventRecordingLoaderHost>();
                EventRecordingLoaderHost recorder = (EventRecordingLoaderHost)(object)proxy;
                recorder.Target = host;
                HostEventSubscriptions = recorder.EventAccessorCalls;
                host = proxy;
            }

            base.BeginLoad(host);
        }

        protected override void PerformLoad(IDesignerSerializationManager serializationManager)
        {
            Calls.Add("PerformLoad");
            ServiceReloadResultsDuringLoad.Add(((IDesignerLoaderService)this).Reload());

            if (LoadException is not null)
            {
                throw LoadException;
            }

            LoaderHost.CreateComponent(typeof(TestRootComponent), "root");
            LoaderHost.CreateComponent(typeof(TestComponent), "child");
            SetBaseComponentClassName("Test.Root");
        }

        protected override void PerformFlush(IDesignerSerializationManager serializationManager)
        {
            Calls.Add("PerformFlush");
            FlushCount++;
            FlushManager = serializationManager;
            FlushAction?.Invoke(this, serializationManager);
        }

        protected override bool IsReloadNeeded()
        {
            Calls.Add("IsReloadNeeded");
            return ReloadNeeded;
        }

        protected override void OnBeginUnload()
        {
            Calls.Add("OnBeginUnload");
            base.OnBeginUnload();
        }

        protected override void OnModifying()
        {
            ModifyingCount++;
            if (ModifyingException is not null)
            {
                throw ModifyingException;
            }
        }

        protected override void ReportFlushErrors(ICollection errors)
        {
            if (!CaptureFlushErrors)
            {
                base.ReportFlushErrors(errors);
                return;
            }

            ReportedErrors = [.. errors.Cast<object>()];
        }
    }

    // Forwards every loader-host call to the real designer host while recording how the loader subscribes to
    // and unsubscribes from the host's activation events.
    public class EventRecordingLoaderHost : DispatchProxy
    {
        public object? Target { get; set; }

        public List<(string Accessor, Delegate? Handler)> EventAccessorCalls { get; } = [];

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            ArgumentNullException.ThrowIfNull(targetMethod);

            if (targetMethod.Name is "add_Activated" or "remove_Activated" or "add_Deactivated" or "remove_Deactivated")
            {
                EventAccessorCalls.Add((targetMethod.Name, args?[0] as Delegate));
            }

            try
            {
                return targetMethod.Invoke(Target, args);
            }
            catch (TargetInvocationException ex) when (ex.InnerException is not null)
            {
                ExceptionDispatchInfo.Throw(ex.InnerException);
                throw;
            }
        }
    }

    // Design hosts such as Visual Studio publish the DesignSurfaceManager as a service; the loader's idle-time
    // reload looks it up to confirm that its surface is still the active one.
    private sealed class TestDesignSurfaceManager : DesignSurfaceManager
    {
        public TestDesignSurfaceManager() => ServiceContainer.AddService(typeof(DesignSurfaceManager), this);
    }

    // A designable root with a minimal root designer. Unlike the Form designer, it installs no menu commands,
    // so activating the designer never queries the system clipboard to update paste status.
    [Designer(typeof(TestRootDesigner), typeof(IRootDesigner))]
    private sealed class TestRootComponent : Component
    {
    }

    private sealed class TestRootDesigner : ComponentDesigner, IRootDesigner
    {
        ViewTechnology[] IRootDesigner.SupportedTechnologies => [ViewTechnology.Default];

        object IRootDesigner.GetView(ViewTechnology technology) => throw new NotSupportedException();
    }

    private sealed class TestComponent : Component
    {
        public string? Text { get; set; }
    }
}
