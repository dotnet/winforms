// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.ComponentModel.Design;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Windows.Forms.Layout;
using Moq;
using Windows.Win32.System.Variant;
using Windows.Win32.UI.Accessibility;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests the component state and services associated with a control site.
/// </summary>
public class ControlSiteLifetimeTests
{
    [WinFormsFact]
    public void Site_ReplaceAndClear_UsesCurrentComponentState()
    {
        // Site names stay live, but a local control name takes precedence even after the site changes.
        Mock<IContainer> firstContainer = new();
        Mock<IContainer> secondContainer = new();
        Mock<ISite> first = CreateSite(designMode: true);
        first.SetupProperty(site => site.Name, "first");
        first.SetupGet(site => site.Container).Returns(firstContainer.Object);
        Mock<ISite> second = CreateSite(designMode: false);
        second.SetupProperty(site => site.Name, "second");
        second.SetupGet(site => site.Container).Returns(secondContainer.Object);
        using SiteAwareControl control = new();

        Assert.False(control.IsInDesignMode);
        control.Site = first.Object;

        Assert.Same(first.Object, control.Site);
        Assert.Same(firstContainer.Object, control.Container);
        Assert.True(control.IsInDesignMode);
        Assert.Equal("first", control.Name);
        first.Object.Name = "renamed";
        Assert.Equal("renamed", control.Name);

        control.Name = "local";
        Assert.Equal("renamed", first.Object.Name);
        control.Site = second.Object;

        Assert.Same(second.Object, control.Site);
        Assert.Same(secondContainer.Object, control.Container);
        Assert.False(control.IsInDesignMode);
        Assert.Equal("local", control.Name);
        Assert.Equal("second", second.Object.Name);
        control.Name = null;
        Assert.Equal("second", control.Name);

        control.Site = null;

        Assert.Null(control.Site);
        Assert.Null(control.Container);
        Assert.Empty(control.Name);
        Assert.False(control.IsInDesignMode);
        Assert.False(control.IsHandleCreated);
    }

    [WinFormsFact]
    public void IsAncestorSiteInDesignMode_TracksParentSiteThroughRuntimeSite()
    {
        // A runtime-sited child can still be inside a design-mode ancestor; detaching that ancestor clears the result.
        using Control parent = new();
        using SiteAwareControl child = new() { Parent = parent };

        Assert.False(child.IsAncestorSiteInDesignMode);
        parent.Site = CreateSite(designMode: true).Object;
        Assert.True(child.IsAncestorSiteInDesignMode);

        child.Site = CreateSite(designMode: false).Object;
        Assert.True(child.IsAncestorSiteInDesignMode);
        Assert.False(child.IsInDesignMode);

        parent.Site = CreateSite(designMode: false).Object;
        Assert.False(child.IsAncestorSiteInDesignMode);
        parent.Site = CreateSite(designMode: true).Object;
        Assert.True(child.IsAncestorSiteInDesignMode);
        parent.Site = null;
        Assert.False(child.IsAncestorSiteInDesignMode);

        child.Site = CreateSite(designMode: true).Object;
        Assert.True(child.IsAncestorSiteInDesignMode);
        Assert.False(parent.IsHandleCreated);
        Assert.False(child.IsHandleCreated);
    }

    [WinFormsFact]
    public void Site_AmbientLookupThrows_KeepsCurrentSite()
    {
        // A site that fails service lookup cannot take over the control's existing component state.
        Mock<ISite> current = CreateSite(designMode: true);
        current.SetupGet(site => site.Name).Returns("current");
        InvalidOperationException failure = new("Service lookup failed.");
        Mock<ISite> rejected = CreateSite(designMode: false);
        rejected.Setup(site => site.GetService(typeof(AmbientProperties))).Throws(failure);
        using SiteAwareControl control = new() { Site = current.Object };

        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => control.Site = rejected.Object));
        Assert.Same(current.Object, control.Site);
        Assert.Equal("current", control.Name);
        Assert.True(control.IsInDesignMode);
        Assert.False(control.IsHandleCreated);
    }

    [WinFormsFact]
    public void Site_ReplaceAndClear_RoutesLayoutNotificationsOnlyToCurrentDesignSite()
    {
        // Each bounds change reaches only the current design-mode provider, with no calls after detachment.
        Mock<IComponentChangeService> first = new();
        Mock<IComponentChangeService> second = new();
        Mock<IComponentChangeService> runtime = new();
        using Control control = new();
        IArrangedElement element = control;
        Rectangle firstBounds = new(10, 20, 30, 40);
        Rectangle secondBounds = new(20, 30, 40, 50);
        Rectangle runtimeBounds = new(30, 40, 50, 60);
        Rectangle detachedBounds = new(40, 50, 60, 70);

        control.Site = CreateSite(designMode: true, changeService: first).Object;
        element.SetBounds(firstBounds, BoundsSpecified.All);
        Assert.Equal(firstBounds, control.Bounds);
        VerifyBoundsNotifications(first, control);

        control.Site = CreateSite(designMode: true, changeService: second).Object;
        element.SetBounds(secondBounds, BoundsSpecified.All);
        Assert.Equal(secondBounds, control.Bounds);
        VerifyBoundsNotifications(second, control);

        control.Site = null;
        element.SetBounds(detachedBounds, BoundsSpecified.All);
        Assert.Equal(detachedBounds, control.Bounds);

        control.Site = CreateSite(designMode: false, changeService: runtime).Object;
        element.SetBounds(runtimeBounds, BoundsSpecified.All);
        Assert.Equal(runtimeBounds, control.Bounds);

        first.VerifyNoOtherCalls();
        second.VerifyNoOtherCalls();
        runtime.VerifyNoOtherCalls();
        Assert.False(control.IsHandleCreated);
    }

    [WinFormsFact]
    public void Site_Changes_UpdateAutomationIdWithoutResettingAccessibilityMetadata()
    {
        // Re-siting must not reset explicit metadata or use the site's component name as the accessible name.
        Mock<ISite> first = CreateSite(designMode: true);
        first.SetupGet(site => site.Name).Returns("first site");
        Mock<ISite> second = CreateSite(designMode: false);
        second.SetupGet(site => site.Name).Returns("second site");
        using Control control = new()
        {
            Text = "&Control text",
            AccessibleName = "Custom name",
            AccessibleDescription = "Custom description",
            AccessibleDefaultActionDescription = "Custom action",
            AccessibleRole = AccessibleRole.Link
        };
        AccessibleObject accessibleObject = control.AccessibilityObject;

        AssertMetadata(expectedAutomationId: string.Empty);
        control.Site = first.Object;
        AssertMetadata(expectedAutomationId: "first site");
        control.Site = second.Object;
        AssertMetadata(expectedAutomationId: "second site");
        control.AccessibleName = null;
        Assert.Equal("second site", control.Name);
        Assert.Equal("Control text", accessibleObject.Name);
        control.AccessibleName = "Custom name";

        control.Name = "local";
        AssertMetadata(expectedAutomationId: "local");
        control.Name = null;
        control.Site = null;
        AssertMetadata(expectedAutomationId: string.Empty);
        Assert.False(control.IsHandleCreated);

        void AssertMetadata(string expectedAutomationId)
        {
            Assert.Same(accessibleObject, control.AccessibilityObject);
            Assert.Equal("Custom name", accessibleObject.Name);
            Assert.Equal("Custom description", accessibleObject.Description);
            Assert.Equal("Custom action", accessibleObject.DefaultAction);
            Assert.Equal(AccessibleRole.Link, accessibleObject.Role);
            using VARIANT automationId = accessibleObject.GetPropertyValue(UIA_PROPERTY_ID.UIA_AutomationIdPropertyId);
            Assert.Equal(expectedAutomationId, ((BSTR)automationId).ToString());
        }
    }

    [WinFormsTheory]
    [InlineData(SiteExit.Replace)]
    [InlineData(SiteExit.Clear)]
    [InlineData(SiteExit.Dispose)]
    public void Site_Detach_ReleasesSiteAndProviders(SiteExit exit)
    {
        // The old site, cached ambient service and event provider can die even while the control is still alive.
        using Control control = new();
        var (site, ambient, changeService) = DetachServiceSite(control, exit);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.False(site.IsAlive);
        Assert.False(ambient.IsAlive);
        Assert.False(changeService.IsAlive);
        Assert.False(control.IsHandleCreated);
        GC.KeepAlive(control);
    }

    private static Mock<ISite> CreateSite(bool designMode, Mock<IComponentChangeService>? changeService = null)
    {
        Mock<ISite> site = new();
        site.SetupGet(s => s.DesignMode).Returns(designMode);
        if (changeService is not null)
        {
            site.Setup(s => s.GetService(typeof(IComponentChangeService))).Returns(changeService.Object);
        }

        return site;
    }

    private static void VerifyBoundsNotifications(Mock<IComponentChangeService> service, Control control)
    {
        service.Verify(s => s.OnComponentChanging(
            control, It.Is<MemberDescriptor>(property => property.Name == nameof(Control.Size))), Times.Once());
        service.Verify(s => s.OnComponentChanging(
            control, It.Is<MemberDescriptor>(property => property.Name == nameof(Control.Location))), Times.Once());
        service.Verify(s => s.OnComponentChanged(
            control, It.Is<MemberDescriptor>(property => property.Name == nameof(Control.Size)), null, null), Times.Once());
        service.Verify(s => s.OnComponentChanged(
            control, It.Is<MemberDescriptor>(property => property.Name == nameof(Control.Location)), null, null), Times.Once());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (WeakReference Site, WeakReference Ambient, WeakReference ChangeService) DetachServiceSite(
        Control control, SiteExit exit)
    {
        AmbientProperties ambient = new();
        Mock<IComponentChangeService> changeService = new();
        SiteServiceContainer container = new(ambient, changeService);
        container.Add(control, "original");
        ISite site = Assert.IsAssignableFrom<ISite>(control.Site);
        ((IArrangedElement)control).SetBounds(new Rectangle(10, 20, 30, 40), BoundsSpecified.All);
        VerifyBoundsNotifications(changeService, control);

        switch (exit)
        {
            case SiteExit.Replace:
                ISite replacement = CreateSite(designMode: false).Object;
                control.Site = replacement;
                Assert.Same(replacement, control.Site);
                break;
            case SiteExit.Clear:
                control.Site = null;
                Assert.Null(control.Site);
                break;
            case SiteExit.Dispose:
                control.Dispose();
                Assert.True(control.IsDisposed);
                Assert.Null(control.Site);
                Assert.Empty(container.Components);
                break;
        }

        return (new(site), new(ambient), new(changeService.Object));
    }

    /// <summary>
    ///  Ways a control stops using its original site.
    /// </summary>
    public enum SiteExit
    {
        Replace,
        Clear,
        Dispose
    }

    /// <summary>
    ///  Exposes the component's protected design-mode property.
    /// </summary>
    private sealed class SiteAwareControl : Control
    {
        public bool IsInDesignMode => DesignMode;
    }

    /// <summary>
    ///  Supplies design-mode sites without creating a designer host.
    /// </summary>
    private sealed class SiteServiceContainer(AmbientProperties ambient, Mock<IComponentChangeService> changeService) : Container
    {
        /// <inheritdoc/>
        protected override ISite CreateSite(IComponent component, string? name)
        {
            Mock<ISite> site = ControlSiteLifetimeTests.CreateSite(designMode: true, changeService: changeService);
            site.SetupGet(s => s.Component).Returns(component);
            site.SetupGet(s => s.Container).Returns(this);
            site.SetupProperty(s => s.Name, name);
            site.Setup(s => s.GetService(typeof(AmbientProperties))).Returns(ambient);
            return site.Object;
        }
    }
}
