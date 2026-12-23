// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel.Design.Serialization;
using Moq;

namespace System.ComponentModel.Design.Tests;

public class DesignSurfaceEmptyStateTests
{
    // A freshly constructed surface that has never been loaded exposes an empty container through
    // both the surface and its public designer host service, has no root component, and reports
    // that it is not loaded and has no load errors.
    [WinFormsTheory]
    [BoolData]
    public void DesignSurface_Empty_ExposesEmptyStateThroughPublicServices(bool useParentProvider)
    {
        using ServiceContainer parentProvider = new();
        using DesignSurface surface = useParentProvider ? new(parentProvider) : new();

        IDesignerHost host = surface.GetService(typeof(IDesignerHost)).Should().BeAssignableTo<IDesignerHost>().Subject;

        surface.ComponentContainer.Should().BeSameAs(host.Container);
        surface.ComponentContainer.Components.Count.Should().Be(0);
        host.RootComponent.Should().BeNull();
        host.RootComponentClassName.Should().BeNull();
        host.Loading.Should().BeFalse();
        surface.IsLoaded.Should().BeFalse();
        surface.LoadErrors.Count.Should().Be(0);
        surface.GetService(typeof(IContainer)).Should().BeSameAs(host);
        surface.GetService(typeof(DesignSurface)).Should().BeSameAs(surface);
    }

    // Reading View before any load fails with the surface's "no root component" error, carries no inner
    // exception, and does not create a root, add components, or change the surface's loaded state.
    // Repeating the read fails the same way.
    [WinFormsFact]
    public void DesignSurface_Empty_View_ThrowsNoRootComponentWithoutSideEffects()
    {
        using DesignSurface surface = new();
        IDesignerHost host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;

        for (int i = 0; i < 2; i++)
        {
            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => surface.View);
            exception.Message.Should().Be(SR.DesignSurfaceNoRootComponent);
            exception.HelpLink.Should().Be(SR.DesignSurfaceNoRootComponent);
            exception.InnerException.Should().BeNull();

            host.RootComponent.Should().BeNull();
            surface.ComponentContainer.Components.Count.Should().Be(0);
            surface.IsLoaded.Should().BeFalse();
            surface.LoadErrors.Count.Should().Be(0);
        }
    }

    // Disposing a surface that was never loaded raises only Disposed (no load, unload or flush events). Services
    // are still reachable from the Disposed handler so listeners can detach, and afterwards the surface
    // withdraws its services, keeps reporting not loaded with no errors, and rejects further use without
    // ever invoking a designer loader.
    [WinFormsFact]
    public void DesignSurface_DisposeBeforeLoad_RaisesOnlyDisposedAndRejectsFurtherUse()
    {
        DesignSurface surface = new();
        IDesignerHost host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;
        List<string> events = [];
        object? disposedSender = null;
        EventArgs? disposedArgs = null;
        IDesignerHost? hostDuringDisposed = null;

        surface.Disposed += (sender, e) =>
        {
            events.Add(nameof(DesignSurface.Disposed));
            disposedSender = sender;
            disposedArgs = e;
            hostDuringDisposed = surface.GetService(typeof(IDesignerHost)) as IDesignerHost;
        };
        surface.Loading += (sender, e) => events.Add(nameof(DesignSurface.Loading));
        surface.Loaded += (sender, e) => events.Add(nameof(DesignSurface.Loaded));
        surface.Unloading += (sender, e) => events.Add(nameof(DesignSurface.Unloading));
        surface.Unloaded += (sender, e) => events.Add(nameof(DesignSurface.Unloaded));
        surface.Flushed += (sender, e) => events.Add(nameof(DesignSurface.Flushed));

        surface.Dispose();

        events.Should().Equal(nameof(DesignSurface.Disposed));
        disposedSender.Should().BeSameAs(surface);
        disposedArgs.Should().BeSameAs(EventArgs.Empty);
        hostDuringDisposed.Should().BeSameAs(host);

        host.RootComponent.Should().BeNull();
        surface.IsLoaded.Should().BeFalse();
        surface.LoadErrors.Count.Should().Be(0);
        surface.GetService(typeof(IDesignerHost)).Should().BeNull();
        surface.GetService(typeof(DesignSurface)).Should().BeNull();

        Mock<DesignerLoader> mockLoader = new(MockBehavior.Strict);
        Mock<IComponent> mockComponent = new(MockBehavior.Strict);
        AssertDisposed(() => _ = surface.ComponentContainer);
        AssertDisposed(() => _ = surface.View);
        AssertDisposed(() => surface.BeginLoad(mockLoader.Object));
        AssertDisposed(() => surface.BeginLoad(typeof(Component)));
        AssertDisposed(() => surface.CreateNestedContainer(mockComponent.Object));
        mockLoader.VerifyNoOtherCalls();

        events.Should().Equal(nameof(DesignSurface.Disposed));

        static void AssertDisposed(Action action) =>
            Assert.Throws<ObjectDisposedException>(action).ObjectName.Should().Be(typeof(DesignSurface).FullName);
    }
}
