// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using Windows.Win32.System.Com;
using Windows.Win32.System.Ole;
using Windows.Win32.Web.MsHtml;
using static Interop.Mshtml;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Verifies hosting through a derived WebBrowser site.
/// </summary>
[Collection("Sequential")] // The native WebBrowser cannot be instantiated on concurrent UI threads.
public class WebBrowserSiteTests
{
    // Scenario: the legacy browser uses the host's custom site and drops the site on disposal, even if the OCX is still alive.
    [WinFormsFact]
    public unsafe void CustomSite_RunningBrowser_UsesLegacyEngineAndDetachesOnDispose()
    {
        using SiteBrowser browser = new() { Visible = false };
        using SiteBrowser otherBrowser = new();

        WebBrowserSiteBase site = browser.ActiveXSite;
        Assert.True(browser.UsesCustomSite);
        Assert.Same(browser, site.Host);
        Assert.Same(otherBrowser, otherBrowser.ActiveXSite.Host);
        Assert.NotSame(site, otherBrowser.ActiveXSite);
        Assert.Null(browser.ActiveXInstance);
        Assert.False(browser.IsHandleCreated);
        using var siteObserver = ComHelpers.GetComScope<IOleClientSite>(site);
        siteObserver.Value->AddRef();
        uint initialSiteReferences = siteObserver.Value->Release();

        browser.TransitionUpTo(WebBrowserHelper.AXState.Running);
        browser.TransitionUpTo(WebBrowserHelper.AXState.Running);
        Assert.Equal(WebBrowserHelper.AXState.Running, browser.ActiveXState);
        Assert.Equal(1, browser.SiteCreations);
        // Inspect the real subscription without depending on which native property changes raise a callback.
        FieldInfo? connectionPointField = typeof(WebBrowserSiteBase).GetField("_connectionPoint", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(connectionPointField);
        var propertySubscription = Assert.IsType<AxHost.ConnectionPointCookie>(connectionPointField.GetValue(site));
        Assert.True(propertySubscription.Connected);

        object? instance = browser.ActiveXInstance;
        Assert.NotNull(instance);
        using (var engine = ComHelpers.GetComScope<IWebBrowser2>(instance))
        {
            Assert.False(engine.IsNull);
        }

        using var oleObject = ComHelpers.GetComScope<IOleObject>(instance);
        using (ComScope<IOleClientSite> installedSite = new(null))
        {
            Assert.Equal(HRESULT.S_OK, oleObject.Value->GetClientSite(installedSite));
            Assert.False(installedSite.IsNull);
            Assert.Same(site, ComHelpers.GetObjectForIUnknown(installedSite.AsUnknown));
        }

        // The OCX can ask the site for its parent window while being sited.
        HWND hostWindow = browser.HWNDInternal;
        if (!hostWindow.IsNull)
        {
            Assert.False(PInvoke.IsWindowVisible(hostWindow));
        }

        browser.Dispose();
        browser.Dispose();

        Assert.False(propertySubscription.Connected);
        // Keep the OCX alive across disposal so releasing the RCW alone cannot pass this assertion.
        using ComScope<IOleClientSite> detachedSite = new(null);
        oleObject.Value->GetClientSite(detachedSite).ThrowOnFailure();
        Assert.True(detachedSite.IsNull);
        siteObserver.Value->AddRef();
        Assert.Equal(initialSiteReferences, siteObserver.Value->Release());
        Assert.Null(browser.ActiveXInstance);
        Assert.Equal(WebBrowserHelper.AXState.Passive, browser.ActiveXState);
        Assert.False(browser.IsHandleCreated);
        if (!hostWindow.IsNull)
        {
            Assert.False(PInvoke.IsWindow(hostWindow));
        }
    }

    // Scenario: disposing the host disconnects a property callback delivered through its derived site's connection point.
    [WinFormsFact]
    public void CustomSite_PropertyConnection_StopsDeliveringCallbacksAfterHostDisposal()
    {
        const int PropertyId = 42;
        using PropertyConnection source = new();
        using SiteBrowser browser = new();
        WebBrowserSiteBase site = browser.ActiveXSite;

        // Supply a local source to the site without loading the native engine.
        browser._activeXInstance = source;
        try
        {
            site.StartEvents();
            site.StartEvents();
        }
        finally
        {
            browser._activeXInstance = null;
        }

        Assert.Equal(1, source.AdviseCalls);
        source.Notify(PropertyId);
        Assert.Equal(PropertyId, Assert.Single(browser.ChangedProperties));

        browser.Dispose();
        browser.Dispose();

        Assert.Equal(1, source.UnadviseCalls);
        source.Notify(PropertyId);
        Assert.Equal(PropertyId, Assert.Single(browser.ChangedProperties));
        Assert.False(browser.IsHandleCreated);
    }

    // Scenario: the inherited client-site service supplies the owning host's container and frame without creating a window.
    [WinFormsFact]
    public unsafe void CustomSite_ContainerAndWindowContext_ReturnHostServices()
    {
        using SiteBrowser browser = new() { Bounds = new Rectangle(11, 12, 130, 140) };
        var clientSite = (IOleClientSite.Interface)browser.ActiveXSite;
        var inPlaceSite = (IOleInPlaceSite.Interface)browser.ActiveXSite;
        Assert.Equal(HRESULT.E_POINTER, clientSite.GetContainer(null));
        using ComScope<IOleContainer> container = new(null);
        Assert.Equal(HRESULT.S_OK, clientSite.GetContainer(container));
        Assert.False(container.IsNull);
        Assert.Same(browser.GetParentContainer(), ComHelpers.GetObjectForIUnknown(container.AsUnknown));

        RECT position = default;
        RECT clip = default;
        OLEINPLACEFRAMEINFO frameInfo = new() { hwndFrame = (HWND)(nint)1 };
        Assert.Equal(HRESULT.E_POINTER, inPlaceSite.GetWindowContext(null, null, &position, &clip, &frameInfo));
        using ComScope<IOleInPlaceFrame> frame = new(null);
        using SiteBrowser otherBrowser = new();
        using var existingDocument = ComHelpers.GetComScope<IOleInPlaceUIWindow>(otherBrowser.GetParentContainer());
        IOleInPlaceUIWindow* document = existingDocument.Value;
        try
        {
            Assert.Equal(HRESULT.S_OK, inPlaceSite.GetWindowContext(frame, &document, &position, &clip, &frameInfo));
            Assert.True(document is null);
        }
        finally
        {
            if (document is not null && document != existingDocument.Value)
            {
                document->Release();
            }
        }

        Assert.False(frame.IsNull);
        Assert.Same(browser.GetParentContainer(), ComHelpers.GetObjectForIUnknown(frame.AsUnknown));
        Assert.Equal(browser.Bounds, (Rectangle)position);
        Assert.Equal((Rectangle)WebBrowserHelper.GetClipRect(), (Rectangle)clip);
        Assert.Equal((uint)Marshal.SizeOf<OLEINPLACEFRAMEINFO>(), frameInfo.cb);
        Assert.True(frameInfo.hwndFrame.IsNull);
        Assert.False(browser.IsHandleCreated);
    }

    // Scenario: the custom site inherits UI activation and implicit UI deactivation from the standard site.
    [WinFormsFact]
    public unsafe void CustomSite_UiActivationAndInPlaceDeactivation_UpdateHostState()
    {
        using SiteBrowser browser = new();
        var inPlaceSite = (IOleInPlaceSite.Interface)browser.ActiveXSite;
        Assert.Equal(HRESULT.S_OK, inPlaceSite.CanInPlaceActivate());
        Assert.Equal(HRESULT.E_INVALIDARG, inPlaceSite.OnPosRectChange(null));

        // Model the state after OLE in-place activation without invoking the OCX's UI verbs.
        try
        {
            for (int cycle = 0; cycle < 2; cycle++)
            {
                browser.ActiveXState = WebBrowserHelper.AXState.InPlaceActive;
                Assert.Equal(HRESULT.S_OK, inPlaceSite.OnUIActivate());
                Assert.Equal(WebBrowserHelper.AXState.UIActive, browser.ActiveXState);
                Assert.True(browser.GetAXHostState(WebBrowserHelper.s_addedSelectionHandler));
                Assert.Equal(HRESULT.S_OK, inPlaceSite.OnInPlaceDeactivate());
                Assert.Equal(WebBrowserHelper.AXState.Running, browser.ActiveXState);
                Assert.False(browser.GetAXHostState(WebBrowserHelper.s_addedSelectionHandler));
            }

            Assert.False(browser.IsHandleCreated);
        }
        finally
        {
            browser.ActiveXState = WebBrowserHelper.AXState.Passive;
        }
    }

    // Scenario: the inherited MSHTML host-settings interface reflects the subclass owner's scrollbar preference.
    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public unsafe void CustomSite_GetHostInfo_UsesHostScrollBarPreference(bool enabled)
    {
        using SiteBrowser browser = new() { ScrollBarsEnabled = enabled };
        var hostUi = (IDocHostUIHandler)browser.ActiveXSite;
        Assert.Equal(HRESULT.E_POINTER, hostUi.GetHostInfo(null));
        DOCHOSTUIINFO info = default;
        Assert.Equal(HRESULT.S_OK, hostUi.GetHostInfo(&info));
        DOCHOSTUIFLAG expected = enabled
            ? DOCHOSTUIFLAG.DOCHOSTUIFLAG_FLAT_SCROLLBAR
            : DOCHOSTUIFLAG.DOCHOSTUIFLAG_SCROLL_NO;
        Assert.Equal(
            expected,
            info.dwFlags & (DOCHOSTUIFLAG.DOCHOSTUIFLAG_FLAT_SCROLLBAR | DOCHOSTUIFLAG.DOCHOSTUIFLAG_SCROLL_NO));
        Assert.Null(browser.ActiveXInstance);
        Assert.False(browser.IsHandleCreated);
    }

    /// <summary>
    ///  Installs a custom site while leaving the browser's native engine and OLE client-site wiring intact.
    /// </summary>
    private sealed class SiteBrowser : WebBrowser
    {
        public int SiteCreations { get; private set; }

        public bool UsesCustomSite => ActiveXSite is CustomSite;

        public List<int> ChangedProperties { get; } = [];

        /// <inheritdoc/>
        protected override WebBrowserSiteBase CreateWebBrowserSiteBase()
        {
            SiteCreations++;
            return new CustomSite(this);
        }

        /// <inheritdoc/>
        public override void Refresh()
        {
            // Setting ScrollBarsEnabled normally refreshes the document.
        }

        /// <summary>
        ///  Records property notifications delivered to the derived site.
        /// </summary>
        private sealed class CustomSite(SiteBrowser host) : WebBrowserSite(host)
        {
            /// <inheritdoc/>
            internal override void OnPropertyChanged(int dispid) => ((SiteBrowser)Host).ChangedProperties.Add(dispid);
        }
    }

    /// <summary>
    ///  Delivers property notifications through the site's COM connection point on the owning STA.
    /// </summary>
    private sealed unsafe class PropertyConnection :
        IConnectionPoint.Interface,
        IConnectionPointContainer.Interface,
        IManagedWrapper<IConnectionPoint, IConnectionPointContainer>,
        IDisposable
    {
        private const uint Cookie = 1;
        private IPropertyNotifySink* _sink;

        public int AdviseCalls { get; private set; }

        public int UnadviseCalls { get; private set; }

        public HRESULT FindConnectionPoint(Guid* iid, IConnectionPoint** connectionPoint)
        {
            *connectionPoint = null;
            if (*iid != typeof(IPropertyNotifySink.Interface).GUID)
            {
                return HRESULT.E_NOINTERFACE;
            }

            *connectionPoint = ComHelpers.GetComPointer<IConnectionPoint>(this);
            return HRESULT.S_OK;
        }

        public HRESULT Advise(IUnknown* sink, uint* cookie)
        {
            AdviseCalls++;
            *cookie = 0;
            if (_sink is not null)
            {
                return HRESULT.E_FAIL;
            }

            IPropertyNotifySink* propertySink = null;
            HRESULT result = sink->QueryInterface(IID.Get<IPropertyNotifySink>(), (void**)&propertySink);
            if (result.Succeeded)
            {
                _sink = propertySink;
                *cookie = Cookie;
            }

            return result;
        }

        public HRESULT Unadvise(uint cookie)
        {
            UnadviseCalls++;
            if (cookie != Cookie || _sink is null)
            {
                return HRESULT.E_INVALIDARG;
            }

            Dispose();
            return HRESULT.S_OK;
        }

        public void Notify(int dispid)
        {
            if (_sink is not null)
            {
                _sink->OnChanged(dispid).ThrowOnFailure();
            }
        }

        public void Dispose() => DisposeHelper.NullAndRelease(ref _sink);

        public HRESULT GetConnectionInterface(Guid* iid)
        {
            *iid = typeof(IPropertyNotifySink.Interface).GUID;
            return HRESULT.S_OK;
        }

        public HRESULT GetConnectionPointContainer(IConnectionPointContainer** container)
        {
            *container = ComHelpers.GetComPointer<IConnectionPointContainer>(this);
            return HRESULT.S_OK;
        }

        public HRESULT EnumConnections(IEnumConnections** connections)
        {
            *connections = null;
            return HRESULT.E_NOTIMPL;
        }

        public HRESULT EnumConnectionPoints(IEnumConnectionPoints** points)
        {
            *points = null;
            return HRESULT.E_NOTIMPL;
        }
    }
}
