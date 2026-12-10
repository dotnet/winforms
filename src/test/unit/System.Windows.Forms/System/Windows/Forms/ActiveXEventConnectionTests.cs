// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.InteropServices;
using Windows.Win32.System.Com;
using Windows.Win32.System.Ole;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Verifies that ActiveX event and interface ownership follows the host lifetime.
/// </summary>
[Collection("Sequential")] // The native WebBrowser control is not safe to instantiate on concurrent UI threads.
public class ActiveXEventConnectionTests
{
    // Scenario: repeated activation and disposal call the generated-host hooks once, with
    // the native OCX still available during sink creation and teardown.
    [WinFormsFact]
    public unsafe void AxHost_Dispose_DisconnectsRunningSinkBeforeReleasingOcx()
    {
        using EventAxHost host = new();
        using var sinkObserver = ComHelpers.GetComScope<IUnknown>(host.Sink);
        uint unsubscribedReferences = GetReferenceCount(sinkObserver.Value);

        host.CreateControl();
        object? ocx = host.GetOcx();
        Assert.NotNull(ocx);
        AxHost.ConnectionPointCookie? cookie = host.Cookie;
        Assert.NotNull(cookie);
        Assert.Same(ocx, host.AttachedOcx);
        Assert.True(cookie.Connected);
        Assert.Equal(unsubscribedReferences + 1, GetReferenceCount(sinkObserver.Value));
        Assert.Equal(new[] { "attach", "connect" }, host.Hooks);

        host.CreateControl();
        _ = host.Handle;
        Assert.Equal(new[] { "attach", "connect" }, host.Hooks);

        host.Dispose();
        host.Dispose();

        Assert.Equal(new[] { "attach", "connect", "disconnect" }, host.Hooks);
        Assert.True(host.ConnectedAtTeardown);
        Assert.True(host.OcxUsableAtTeardown);
        Assert.Same(ocx, host.OcxAtTeardown);
        Assert.False(cookie.Connected);
        Assert.Equal(unsubscribedReferences, host.SinkReferencesAfterDisconnect);
        Assert.Equal(unsubscribedReferences, GetReferenceCount(sinkObserver.Value));
        Assert.Null(host.GetOcx());
        AssertReleasedRcw(ocx);
    }

    // Scenario: entering and leaving Running connects and disconnects once per cycle,
    // even when the same transition is requested repeatedly.
    [WinFormsFact]
    public void WebBrowser_RunningTransition_ConnectsAndDisconnectsSinkOncePerCycle()
    {
        using BrowserEventSource source = new();
        using EventWebBrowser browser = new() { EventSource = source };
        int callbacks = 0;
        browser.FileDownload += (_, _) => callbacks++;

        browser.TransitionUpTo(WebBrowserHelper.AXState.Loaded);
        Assert.Equal(0, browser.CreateSinkCalls);
        Assert.Empty(source.Advised);
        source.PublishDownloadBegin();
        Assert.Equal(0, callbacks);

        browser.TransitionUpTo(WebBrowserHelper.AXState.Running);
        browser.TransitionUpTo(WebBrowserHelper.AXState.Running);
        Assert.Equal(1, browser.CreateSinkCalls);
        Assert.Equal(new uint[] { 1 }, source.Advised);
        Assert.Empty(source.Unadvised);
        source.PublishDownloadBegin();
        Assert.Equal(1, callbacks);

        browser.TransitionDownTo(WebBrowserHelper.AXState.Loaded);
        browser.TransitionDownTo(WebBrowserHelper.AXState.Loaded);
        Assert.Equal(1, browser.DetachSinkCalls);
        Assert.Equal(new uint[] { 1 }, source.Unadvised);
        source.PublishDownloadBegin();
        Assert.Equal(1, callbacks);

        browser.TransitionUpTo(WebBrowserHelper.AXState.Running);
        Assert.Equal(2, browser.CreateSinkCalls);
        Assert.Equal(new uint[] { 1, 2 }, source.Advised);
        source.PublishDownloadBegin();
        Assert.Equal(2, callbacks);

        browser.Dispose();
        Assert.Equal(new uint[] { 1, 2 }, source.Unadvised);
        source.PublishDownloadBegin();
        Assert.Equal(2, callbacks);
    }

    // Scenario: replacing the event sink disconnects the old cookie, and neither an explicitly
    // detached sink nor a disposed browser receives another callback from the source.
    [WinFormsFact]
    public void WebBrowser_EventSink_ReplacementDetachmentAndDisposalLeaveNoDuplicateCallbacks()
    {
        using BrowserEventSource source = new();
        using EventWebBrowser browser = new() { EventSource = source };
        int callbacks = 0;
        browser.FileDownload += (_, _) => callbacks++;

        browser.ConnectSink();
        Assert.Equal(new uint[] { 1 }, source.Advised);
        Assert.Empty(source.Unadvised);
        source.PublishDownloadBegin();
        Assert.Equal(1, callbacks);

        browser.ConnectSink();
        Assert.Equal(new uint[] { 1, 2 }, source.Advised);
        Assert.Equal(new uint[] { 1 }, source.Unadvised);
        source.PublishDownloadBegin();
        Assert.Equal(2, callbacks);

        browser.DisconnectSink();
        browser.DisconnectSink();
        Assert.Equal(new uint[] { 1, 2 }, source.Unadvised);
        source.PublishDownloadBegin();
        Assert.Equal(2, callbacks);

        browser.ConnectSink();
        Assert.Equal(new uint[] { 1, 2, 3 }, source.Advised);
        source.PublishDownloadBegin();
        Assert.Equal(3, callbacks);

        browser.Dispose();
        browser.Dispose();
        Assert.Equal(new uint[] { 1, 2, 3 }, source.Unadvised);
        source.PublishDownloadBegin();
        Assert.Equal(3, callbacks);
    }

    // Scenario: a failed replacement removes the original subscription without unadvising
    // a nonexistent cookie; a later successful subscription restores exactly one callback.
    [WinFormsFact]
    public void WebBrowser_EventSink_FailedReplacementDisconnectsOriginalAndCanRetry()
    {
        using BrowserEventSource source = new();
        using EventWebBrowser browser = new() { EventSource = source };
        int callbacks = 0;
        browser.FileDownload += (_, _) => callbacks++;

        browser.ConnectSink();
        source.PublishDownloadBegin();
        Assert.Equal(1, callbacks);

        source.FailAdvise = true;
        Assert.Throws<ArgumentException>(browser.ConnectSink);
        Assert.Equal(2, source.AdviseAttempts);
        Assert.Equal(new uint[] { 1 }, source.Advised);
        Assert.Equal(new uint[] { 1 }, source.Unadvised);
        browser.DisconnectSink();
        Assert.Equal(new uint[] { 1 }, source.Unadvised);
        source.PublishDownloadBegin();
        Assert.Equal(1, callbacks);

        source.FailAdvise = false;
        browser.ConnectSink();
        Assert.Equal(3, source.AdviseAttempts);
        source.PublishDownloadBegin();
        Assert.Equal(2, callbacks);

        browser.Dispose();
        Assert.Equal(new uint[] { 1, 2 }, source.Advised);
        Assert.Equal(new uint[] { 1, 2 }, source.Unadvised);
        source.PublishDownloadBegin();
        Assert.Equal(2, callbacks);
    }

    // Scenario: the interface hook owns a separate native reference; detaching releases it
    // without releasing the OCX, and disposal also releases any reattached interface.
    [WinFormsFact]
    public unsafe void WebBrowser_Dispose_ReleasesReattachedInterfaceAndInvalidatesOcx()
    {
        using EventWebBrowser browser = new();
        browser.TransitionUpTo(WebBrowserHelper.AXState.Loaded);
        object? ocx = browser.ActiveXInstance;
        Assert.NotNull(ocx);
        using var observer = ComHelpers.GetComScope<IUnknown>(ocx);
        uint attachedReferences = GetReferenceCount(observer.Value);

        browser.ReleaseInterfaces();
        uint detachedReferences = GetReferenceCount(observer.Value);
        Assert.True(detachedReferences < attachedReferences);
        Assert.Same(ocx, browser.ActiveXInstance);
        browser.ReleaseInterfaces();
        Assert.Equal(detachedReferences, GetReferenceCount(observer.Value));

        browser.AcquireInterfaces(ocx);
        Assert.Equal(attachedReferences, GetReferenceCount(observer.Value));
        browser.AcquireInterfaces(ocx);
        Assert.Equal(attachedReferences, GetReferenceCount(observer.Value));

        browser.Dispose();
        Assert.Null(browser.ActiveXInstance);
        Assert.Equal(1u, GetReferenceCount(observer.Value));
        AssertReleasedRcw(ocx);
        Assert.Throws<ObjectDisposedException>(() => browser.ReadyState);
        Assert.Null(browser.ActiveXInstance);
        Assert.False(browser.IsHandleCreated);
    }

    private static unsafe void AssertReleasedRcw(object ocx)
        => Assert.Throws<InvalidComObjectException>(() =>
        {
            using ComScope<IUnknown> unexpected = new((IUnknown*)Marshal.GetIUnknownForObject(ocx));
        });

    private static unsafe uint GetReferenceCount(IUnknown* unknown)
    {
        unknown->AddRef();
        return unknown->Release();
    }

    /// <summary>
    ///  Models a generated AxHost wrapper around the registered Windows WebBrowser control.
    /// </summary>
    private sealed class EventAxHost() : AxHost("8856f961-340a-11d0-a96b-00c04fd705a2")
    {
        public List<string> Hooks { get; } = [];
        public object? AttachedOcx { get; private set; }
        public object? OcxAtTeardown { get; private set; }
        public ConnectionPointCookie? Cookie { get; private set; }
        public bool ConnectedAtTeardown { get; private set; }
        public bool OcxUsableAtTeardown { get; private set; }
        public PropertySink Sink { get; } = new();
        public uint SinkReferencesAfterDisconnect { get; private set; }

        protected override void AttachInterfaces()
        {
            Hooks.Add("attach");
            AttachedOcx = GetOcx();
        }

        protected override void CreateSink()
        {
            Hooks.Add("connect");
            Cookie = new(GetOcx()!, Sink, typeof(IPropertyNotifySink.Interface));
        }

        protected override unsafe void DetachSink()
        {
            Hooks.Add("disconnect");
            OcxAtTeardown = GetOcx();
            using var ocx = ComHelpers.TryGetComScope<IOleObject>(OcxAtTeardown, out _);
            OcxUsableAtTeardown = !ocx.IsNull;
            ConnectedAtTeardown = Cookie?.Connected is true;
            Cookie?.Disconnect();
            using var observer = ComHelpers.GetComScope<IUnknown>(Sink);
            SinkReferencesAfterDisconnect = GetReferenceCount(observer.Value) - 1;
        }
    }

    /// <summary>
    ///  Supplies the outgoing property notification interface for the native AxHost fixture.
    /// </summary>
    private sealed class PropertySink : IPropertyNotifySink.Interface, IManagedWrapper<IPropertyNotifySink>
    {
        public HRESULT OnChanged(int dispID) => HRESULT.S_OK;

        public HRESULT OnRequestEdit(int dispID) => HRESULT.S_OK;
    }

    /// <summary>
    ///  Exposes the normal WebBrowser hooks without triggering navigation or in-place activation.
    /// </summary>
    private sealed class EventWebBrowser : WebBrowser
    {
        public BrowserEventSource? EventSource { get; init; }
        public int CreateSinkCalls { get; private set; }
        public int DetachSinkCalls { get; private set; }

        protected override void CreateSink()
        {
            CreateSinkCalls++;
            object? instance = _activeXInstance;
            try
            {
                // The native control still supplies OLE interfaces; only its outgoing events are replaced.
                _activeXInstance = EventSource ?? instance;
                base.CreateSink();
            }
            finally
            {
                _activeXInstance = instance;
            }
        }

        protected override void DetachSink()
        {
            DetachSinkCalls++;
            base.DetachSink();
        }

        public void ConnectSink() => CreateSink();

        public void DisconnectSink() => DetachSink();

        public void AcquireInterfaces(object ocx) => AttachInterfaces(ocx);

        public void ReleaseInterfaces() => DetachInterfaces();
    }

    /// <summary>
    ///  Retains each subscription through COM and invokes the browser's real outgoing dispatch interface.
    /// </summary>
    private sealed unsafe class BrowserEventSource :
        IConnectionPoint.Interface,
        IConnectionPointContainer.Interface,
        IManagedWrapper<IConnectionPoint, IConnectionPointContainer>,
        IDisposable
    {
        private const int DownloadBeginDispatchId = 106;
        private static readonly HRESULT s_cannotConnect = (HRESULT)unchecked((int)0x80040202);
        private static readonly Guid s_eventInterface = typeof(Interop.SHDocVw.DWebBrowserEvents2).GUID;
        private readonly Dictionary<uint, AgileComPointer<IUnknown>> _sinks = [];

        public List<uint> Advised { get; } = [];
        public List<uint> Unadvised { get; } = [];
        public int AdviseAttempts { get; private set; }
        public bool FailAdvise { get; set; }

        public HRESULT GetConnectionInterface(Guid* iid)
        {
            *iid = s_eventInterface;
            return HRESULT.S_OK;
        }

        public HRESULT GetConnectionPointContainer(IConnectionPointContainer** container)
        {
            *container = ComHelpers.GetComPointer<IConnectionPointContainer>(this);
            return HRESULT.S_OK;
        }

        public HRESULT FindConnectionPoint(Guid* iid, IConnectionPoint** connectionPoint)
        {
            *connectionPoint = null;
            if (*iid != s_eventInterface)
            {
                return HRESULT.E_NOINTERFACE;
            }

            *connectionPoint = ComHelpers.GetComPointer<IConnectionPoint>(this);
            return HRESULT.S_OK;
        }

        public HRESULT Advise(IUnknown* sink, uint* cookie)
        {
            AdviseAttempts++;
            *cookie = 0;
            if (FailAdvise)
            {
                return HRESULT.E_FAIL;
            }

            using ComScope<IDispatch> events = new(null);
            Guid iid = s_eventInterface;
            if (sink->QueryInterface(&iid, (void**)events).Failed)
            {
                return s_cannotConnect;
            }

            uint subscription = (uint)Advised.Count + 1;
            _sinks.Add(subscription, new AgileComPointer<IUnknown>(sink, takeOwnership: false));
            Advised.Add(subscription);
            *cookie = subscription;
            return HRESULT.S_OK;
        }

        public HRESULT Unadvise(uint cookie)
        {
            Unadvised.Add(cookie);
            if (!_sinks.Remove(cookie, out var sink))
            {
                return HRESULT.E_INVALIDARG;
            }

            sink.Dispose();
            return HRESULT.S_OK;
        }

        public HRESULT EnumConnections(IEnumConnections** connections)
        {
            *connections = null;
            return HRESULT.E_NOTIMPL;
        }

        public HRESULT EnumConnectionPoints(IEnumConnectionPoints** connectionPoints)
        {
            *connectionPoints = null;
            return HRESULT.E_NOTIMPL;
        }

        public void PublishDownloadBegin()
        {
            foreach (AgileComPointer<IUnknown> retainedSink in _sinks.Values)
            {
                using var sink = retainedSink.GetInterface();
                using ComScope<IDispatch> events = new(null);
                Guid iid = s_eventInterface;
                sink.Value->QueryInterface(&iid, (void**)events).ThrowOnFailure();
                DISPPARAMS arguments = default;
                events.Value->Invoke(
                    DownloadBeginDispatchId,
                    IID.NULL(),
                    PInvokeCore.GetThreadLocale(),
                    DISPATCH_FLAGS.DISPATCH_METHOD,
                    &arguments,
                    null,
                    null,
                    null).ThrowOnFailure();
            }
        }

        public void Dispose()
        {
            foreach (AgileComPointer<IUnknown> sink in _sinks.Values)
            {
                sink.Dispose();
            }

            _sinks.Clear();
        }
    }
}
