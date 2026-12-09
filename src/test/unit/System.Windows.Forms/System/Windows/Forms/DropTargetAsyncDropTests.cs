// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Windows.Win32.System.SystemServices;
using Com = Windows.Win32.System.Com;
using DROPEFFECT = Windows.Win32.System.Ole.DROPEFFECT;
using OleIDropTarget = Windows.Win32.System.Ole.IDropTarget;

#pragma warning disable WFO5003 // Type is for evaluation purposes only

namespace System.Windows.Forms.Tests;

/// <summary>
///  Verifies how the native drop target wrapper negotiates asynchronous drops with
///  <see cref="IDataObjectAsyncCapability"/> sources and <see cref="IAsyncDropTarget"/> owners.
/// </summary>
public unsafe class DropTargetAsyncDropTests
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(30);

    // An opted-in async owner dropped onto by a source in async mode starts the operation, returns
    // immediately with no effect while the handler is still running on a worker thread, and then completes
    // the operation from that worker with the handler's effect.
    // The opt-out switch only disables sync-over-async for ordinary targets, so it must not affect this path.
    [WinFormsTheory]
    [BoolData]
    public void DropTarget_Drop_AsyncOwnerAndAsyncSource_CompletesOnWorkerThread(bool disableSyncOverAsync)
    {
        using AppContextSwitchScope scope = new(AppContextSwitchNames.DragDropDisableSyncOverAsyncSwitchName, disableSyncOverAsync);
        uint retained = MeasureRetainedReferences();

        AsyncCapableDataObject source = new(isAsync: true);
        int startsSeenByHandler = -1;
        int endsSeenByHandler = -1;
        ManualResetEventSlim handlerEntered = new();
        ManualResetEventSlim releaseHandler = new();
        bool handlerReleasedByTest = false;
        AsyncOwner owner = new(DragDropEffects.Copy)
        {
            OnDrop = _ =>
            {
                startsSeenByHandler = source.StartOperationCalls;
                endsSeenByHandler = source.EndOperationCalls;
                handlerEntered.Set();
                handlerReleasedByTest = releaseHandler.Wait(s_timeout);
            }
        };

        using var nativeSource = ComHelpers.GetComScope<Com.IDataObject>(source);
        uint before = GetReferenceCount(nativeSource);

        HRESULT result;
        DROPEFFECT effect;
        try
        {
            // The handler is held open, so Drop must return before the asynchronous drop completes.
            result = Drop(new DropTarget(owner), nativeSource, DragDropEffects.Copy | DragDropEffects.Move, out effect);
            handlerEntered.Wait(s_timeout).Should().BeTrue();
            source.EndOperationCalls.Should().Be(0);
        }
        finally
        {
            releaseHandler.Set();
        }

        result.Should().Be(HRESULT.S_OK);
        effect.Should().Be(DROPEFFECT.DROPEFFECT_NONE);
        source.Ended.Wait(s_timeout).Should().BeTrue();
        handlerReleasedByTest.Should().BeTrue();

        owner.DragDropCalls.Should().Be(0);
        owner.AsyncDragDropCalls.Should().Be(1);
        owner.HandlerThreadId.Should().NotBe(Environment.CurrentManagedThreadId);
        startsSeenByHandler.Should().Be(1);
        endsSeenByHandler.Should().Be(0);

        DragEventArgs args = owner.LastEventArgs!;
        args.Data.Should().NotBeNull();
        args.KeyState.Should().Be((int)MODIFIERKEYS_FLAGS.MK_LBUTTON);
        args.X.Should().Be(10);
        args.Y.Should().Be(20);
        args.AllowedEffect.Should().Be(DragDropEffects.Copy | DragDropEffects.Move);

        source.GetAsyncModeCalls.Should().Be(1);
        source.StartOperationCalls.Should().Be(1);
        source.EndOperationCalls.Should().Be(1);
        source.EndResult.Should().Be(HRESULT.S_OK);
        source.EndBindContextWasNull.Should().BeTrue();
        source.EndEffect.Should().Be((uint)DROPEFFECT.DROPEFFECT_COPY);
        source.EndThreadId.Should().NotBe(Environment.CurrentManagedThreadId);

        WaitForReferenceCount(nativeSource, before + retained).Should().Be(before + retained);
        GC.KeepAlive(owner);
    }

    // When the async handler throws, the worker must still end the operation, reporting failure and
    // no effect, and release the capability so the source is not left waiting for completion.
    [WinFormsFact]
    public void DropTarget_Drop_AsyncOwnerHandlerThrows_EndsOperationWithFailure()
    {
        uint retained = MeasureRetainedReferences();
        AsyncCapableDataObject source = new(isAsync: true);
        AsyncOwner owner = new(DragDropEffects.Copy)
        {
            OnDrop = _ => throw new InvalidOperationException()
        };

        using var nativeSource = ComHelpers.GetComScope<Com.IDataObject>(source);
        uint before = GetReferenceCount(nativeSource);

        HRESULT result = Drop(new DropTarget(owner), nativeSource, DragDropEffects.Copy, out DROPEFFECT effect);

        result.Should().Be(HRESULT.S_OK);
        effect.Should().Be(DROPEFFECT.DROPEFFECT_NONE);
        source.Ended.Wait(s_timeout).Should().BeTrue();

        owner.AsyncDragDropCalls.Should().Be(1);
        owner.DragDropCalls.Should().Be(0);
        source.StartOperationCalls.Should().Be(1);
        source.EndOperationCalls.Should().Be(1);
        source.EndResult.Should().Be(HRESULT.E_UNEXPECTED);
        source.EndEffect.Should().Be((uint)DROPEFFECT.DROPEFFECT_NONE);

        WaitForReferenceCount(nativeSource, before + retained).Should().Be(before + retained);
        GC.KeepAlive(owner);
    }

    // A source that exposes the async capability but is not in async mode (or cannot report its mode)
    // gets an ordinary synchronous drop: the async handler is not used, and the operation is neither
    // started nor ended, for both opted-in async owners and ordinary owners.
    [WinFormsTheory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void DropTarget_Drop_SourceNotInAsyncMode_DropsSynchronously(bool asyncOwner, bool getAsyncModeFails)
    {
        using AppContextSwitchScope scope = new(AppContextSwitchNames.DragDropDisableSyncOverAsyncSwitchName, false);
        uint retained = MeasureRetainedReferences();
        AsyncCapableDataObject source = new(
            isAsync: getAsyncModeFails,
            getAsyncModeResult: getAsyncModeFails ? HRESULT.E_FAIL : HRESULT.S_OK);
        SyncOwner owner = asyncOwner ? new AsyncOwner(DragDropEffects.Move) : new SyncOwner(DragDropEffects.Move);

        using var nativeSource = ComHelpers.GetComScope<Com.IDataObject>(source);
        uint before = GetReferenceCount(nativeSource);

        HRESULT result = Drop(new DropTarget(owner), nativeSource, DragDropEffects.Copy | DragDropEffects.Move, out DROPEFFECT effect);

        result.Should().Be(HRESULT.S_OK);
        effect.Should().Be(DROPEFFECT.DROPEFFECT_MOVE);
        owner.DragDropCalls.Should().Be(1);
        owner.AsyncDragDropCalls.Should().Be(0);
        owner.HandlerThreadId.Should().Be(Environment.CurrentManagedThreadId);
        source.GetAsyncModeCalls.Should().Be(1);
        source.StartOperationCalls.Should().Be(0);
        source.EndOperationCalls.Should().Be(0);
        GetReferenceCount(nativeSource).Should().Be(before + retained);
        GC.KeepAlive(owner);
    }

    // By default an ordinary owner still accepts drops from async-only sources: the operation is
    // started, the regular handler runs synchronously, and the operation ends with the handler's
    // effect before Drop returns.
    [WinFormsFact]
    public void DropTarget_Drop_OrdinaryOwnerAndAsyncSource_UsesSyncOverAsync()
    {
        // Sync-over-async is enabled unless the application opts out.
        AppContextSwitchScope.GetDefaultValueForSwitchInAssembly(
            AppContextSwitchNames.DragDropDisableSyncOverAsyncSwitchName,
            "System.Private.Windows.Core",
            "System.Private.Windows.CoreAppContextSwitches").Should().BeFalse();

        using AppContextSwitchScope scope = new(AppContextSwitchNames.DragDropDisableSyncOverAsyncSwitchName, false);
        uint retained = MeasureRetainedReferences();
        AsyncCapableDataObject source = new(isAsync: true);
        int startsSeenByHandler = -1;
        int endsSeenByHandler = -1;
        SyncOwner owner = new(DragDropEffects.Link)
        {
            OnDrop = _ =>
            {
                startsSeenByHandler = source.StartOperationCalls;
                endsSeenByHandler = source.EndOperationCalls;
            }
        };

        using var nativeSource = ComHelpers.GetComScope<Com.IDataObject>(source);
        uint before = GetReferenceCount(nativeSource);

        HRESULT result = Drop(new DropTarget(owner), nativeSource, DragDropEffects.Link, out DROPEFFECT effect);

        result.Should().Be(HRESULT.S_OK);
        effect.Should().Be(DROPEFFECT.DROPEFFECT_LINK);
        owner.DragDropCalls.Should().Be(1);
        owner.HandlerThreadId.Should().Be(Environment.CurrentManagedThreadId);
        startsSeenByHandler.Should().Be(1);
        endsSeenByHandler.Should().Be(0);
        source.StartOperationCalls.Should().Be(1);
        source.EndOperationCalls.Should().Be(1);
        source.EndResult.Should().Be(HRESULT.S_OK);
        source.EndBindContextWasNull.Should().BeTrue();
        source.EndEffect.Should().Be((uint)DROPEFFECT.DROPEFFECT_LINK);
        source.EndThreadId.Should().Be(Environment.CurrentManagedThreadId);
        GetReferenceCount(nativeSource).Should().Be(before + retained);
        GC.KeepAlive(owner);
    }

    // With the opt-out switch set, an ordinary owner never queries the async capability, so the
    // source's operation is not started or ended and the regular handler runs synchronously.
    [WinFormsFact]
    public void DropTarget_Drop_OrdinaryOwnerWithSyncOverAsyncDisabled_IgnoresAsyncCapability()
    {
        using AppContextSwitchScope scope = new(AppContextSwitchNames.DragDropDisableSyncOverAsyncSwitchName, true);
        uint retained = MeasureRetainedReferences();
        AsyncCapableDataObject source = new(isAsync: true);
        SyncOwner owner = new(DragDropEffects.Copy);

        using var nativeSource = ComHelpers.GetComScope<Com.IDataObject>(source);
        uint before = GetReferenceCount(nativeSource);

        HRESULT result = Drop(new DropTarget(owner), nativeSource, DragDropEffects.Copy, out DROPEFFECT effect);

        result.Should().Be(HRESULT.S_OK);
        effect.Should().Be(DROPEFFECT.DROPEFFECT_COPY);
        owner.DragDropCalls.Should().Be(1);
        source.GetAsyncModeCalls.Should().Be(0);
        source.StartOperationCalls.Should().Be(0);
        source.EndOperationCalls.Should().Be(0);
        GetReferenceCount(nativeSource).Should().Be(before + retained);
        GC.KeepAlive(owner);
    }

    // Implementing the async extension is only an opt-in: a source without the async capability
    // still gets the regular synchronous handler on the calling thread.
    [WinFormsFact]
    public void DropTarget_Drop_AsyncOwnerAndSourceWithoutAsyncCapability_UsesOnDragDrop()
    {
        AsyncOwner owner = new(DragDropEffects.Copy);
        using var nativeSource = ComHelpers.GetComScope<Com.IDataObject>(new PlainDataObject());

        HRESULT result = Drop(new DropTarget(owner), nativeSource, DragDropEffects.Copy | DragDropEffects.Move, out DROPEFFECT effect);

        result.Should().Be(HRESULT.S_OK);
        effect.Should().Be(DROPEFFECT.DROPEFFECT_COPY);
        owner.DragDropCalls.Should().Be(1);
        owner.AsyncDragDropCalls.Should().Be(0);
        owner.HandlerThreadId.Should().Be(Environment.CurrentManagedThreadId);
        GC.KeepAlive(owner);
    }

    // If the source refuses to start the async operation, the failure is returned, no handler runs,
    // the operation is not ended, and the capability reference taken for the drop is released.
    [WinFormsTheory]
    [BoolData]
    public void DropTarget_Drop_StartOperationFails_ReturnsFailureAndReleasesCapability(bool asyncOwner)
    {
        using AppContextSwitchScope scope = new(AppContextSwitchNames.DragDropDisableSyncOverAsyncSwitchName, false);
        AsyncCapableDataObject source = new(isAsync: true, startOperationResult: HRESULT.E_FAIL);
        SyncOwner owner = asyncOwner ? new AsyncOwner(DragDropEffects.Copy) : new SyncOwner(DragDropEffects.Copy);

        using var nativeSource = ComHelpers.GetComScope<Com.IDataObject>(source);
        uint before = GetReferenceCount(nativeSource);

        HRESULT result = Drop(new DropTarget(owner), nativeSource, DragDropEffects.Copy, out _);

        result.Should().Be(HRESULT.E_FAIL);
        owner.DragDropCalls.Should().Be(0);
        owner.AsyncDragDropCalls.Should().Be(0);
        source.StartOperationCalls.Should().Be(1);
        source.EndOperationCalls.Should().Be(0);
        GetReferenceCount(nativeSource).Should().Be(before);
    }

    // When an ordinary handler throws during sync-over-async, the operation must be ended exactly once,
    // reporting failure and no effect, and the capability released exactly once before the exception propagates.
    [WinFormsFact]
    public void DropTarget_Drop_OrdinaryOwnerThrowsDuringSyncOverAsync_EndsOperationOnce()
    {
        using AppContextSwitchScope scope = new(AppContextSwitchNames.DragDropDisableSyncOverAsyncSwitchName, false);
        uint retained = MeasureRetainedReferences();
        AsyncCapableDataObject source = new(isAsync: true);
        SyncOwner owner = new(DragDropEffects.Copy)
        {
            OnDrop = _ => throw new InvalidOperationException()
        };

        using var nativeSource = ComHelpers.GetComScope<Com.IDataObject>(source);
        uint before = GetReferenceCount(nativeSource);
        DropTarget target = new(owner);

        InvalidOperationException? exception = null;
        try
        {
            Drop(target, nativeSource, DragDropEffects.Copy, out _);
        }
        catch (InvalidOperationException e)
        {
            exception = e;
        }

        exception.Should().NotBeNull();
        owner.DragDropCalls.Should().Be(1);
        source.StartOperationCalls.Should().Be(1);
        source.EndOperationCalls.Should().Be(1);
        source.EndResult.Should().Be(HRESULT.E_UNEXPECTED);
        source.EndEffect.Should().Be((uint)DROPEFFECT.DROPEFFECT_NONE);
        GetReferenceCount(nativeSource).Should().Be(before + retained);
        GC.KeepAlive(owner);
    }

    // A null effect pointer is rejected before the source is queried for the async capability.
    [WinFormsFact]
    public void DropTarget_Drop_NullEffect_ReturnsInvalidArgWithoutQueryingAsyncCapability()
    {
        AsyncCapableDataObject source = new(isAsync: true);
        AsyncOwner owner = new(DragDropEffects.Copy);
        using var nativeSource = ComHelpers.GetComScope<Com.IDataObject>(source);

        HRESULT result = ((OleIDropTarget.Interface)new DropTarget(owner)).Drop(
            nativeSource,
            MODIFIERKEYS_FLAGS.MK_LBUTTON,
            default,
            null);

        result.Should().Be(HRESULT.E_INVALIDARG);
        source.GetAsyncModeCalls.Should().Be(0);
        source.StartOperationCalls.Should().Be(0);
        owner.DragDropCalls.Should().Be(0);
        owner.AsyncDragDropCalls.Should().Be(0);
    }

    private static HRESULT Drop(DropTarget target, Com.IDataObject* dataObject, DragDropEffects allowed, out DROPEFFECT effect)
    {
        DROPEFFECT value = (DROPEFFECT)allowed;
        HRESULT result = ((OleIDropTarget.Interface)target).Drop(
            dataObject,
            MODIFIERKEYS_FLAGS.MK_LBUTTON,
            new POINTL { x = 10, y = 20 },
            &value);

        effect = value;
        return result;
    }

    /// <summary>
    ///  Returns how many references the managed <see cref="DataObject"/> created for a drop keeps on the
    ///  native source while the drop's event arguments stay alive, using a source without async support.
    /// </summary>
    private static uint MeasureRetainedReferences()
    {
        SyncOwner owner = new(DragDropEffects.Copy);
        using var nativeSource = ComHelpers.GetComScope<Com.IDataObject>(new PlainDataObject());
        uint before = GetReferenceCount(nativeSource);
        Drop(new DropTarget(owner), nativeSource, DragDropEffects.Copy, out _).Should().Be(HRESULT.S_OK);
        uint retained = GetReferenceCount(nativeSource) - before;
        GC.KeepAlive(owner);
        return retained;
    }

    private static uint GetReferenceCount(Com.IDataObject* dataObject)
    {
        dataObject->AddRef();
        return dataObject->Release();
    }

    // The worker thread releases the capability just after EndOperation returns, so allow it to finish.
    private static uint WaitForReferenceCount(Com.IDataObject* dataObject, uint expected)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        uint count = GetReferenceCount(dataObject);
        while (count != expected && stopwatch.Elapsed < s_timeout)
        {
            Thread.Sleep(10);
            count = GetReferenceCount(dataObject);
        }

        return count;
    }

    private class SyncOwner(DragDropEffects dropEffect) : IDropTarget
    {
        public Action<DragEventArgs>? OnDrop { get; init; }
        public int DragDropCalls { get; private set; }
        public int AsyncDragDropCalls { get; protected set; }
        public int HandlerThreadId { get; protected set; }
        public DragEventArgs? LastEventArgs { get; protected set; }

        public void OnDragDrop(DragEventArgs e)
        {
            DragDropCalls++;
            Handle(e);
        }

        protected void Handle(DragEventArgs e)
        {
            HandlerThreadId = Environment.CurrentManagedThreadId;
            LastEventArgs = e;
            e.Effect = dropEffect;
            OnDrop?.Invoke(e);
        }

        public void OnDragEnter(DragEventArgs e) { }
        public void OnDragLeave(EventArgs e) { }
        public void OnDragOver(DragEventArgs e) { }
    }

    private sealed class AsyncOwner(DragDropEffects dropEffect) : SyncOwner(dropEffect), IAsyncDropTarget
    {
        public void OnAsyncDragDrop(DragEventArgs e)
        {
            AsyncDragDropCalls++;
            Handle(e);
        }
    }

    private abstract class NativeDataObject : Com.IDataObject.Interface
    {
        public HRESULT GetData(Com.FORMATETC* pformatetcIn, Com.STGMEDIUM* pmedium) => HRESULT.E_NOTIMPL;
        public HRESULT GetDataHere(Com.FORMATETC* pformatetc, Com.STGMEDIUM* pmedium) => HRESULT.E_NOTIMPL;
        public HRESULT QueryGetData(Com.FORMATETC* pformatetc) => HRESULT.E_NOTIMPL;
        public HRESULT GetCanonicalFormatEtc(Com.FORMATETC* pformatectIn, Com.FORMATETC* pformatetcOut) => HRESULT.E_NOTIMPL;
        public HRESULT SetData(Com.FORMATETC* pformatetc, Com.STGMEDIUM* pmedium, BOOL fRelease) => HRESULT.E_NOTIMPL;
        public HRESULT EnumFormatEtc(uint dwDirection, Com.IEnumFORMATETC** ppenumFormatEtc) => HRESULT.E_NOTIMPL;
        public HRESULT DAdvise(Com.FORMATETC* pformatetc, uint advf, Com.IAdviseSink* pAdvSink, uint* pdwConnection) => HRESULT.E_NOTIMPL;
        public HRESULT DUnadvise(uint dwConnection) => HRESULT.E_NOTIMPL;
        public HRESULT EnumDAdvise(Com.IEnumSTATDATA** ppenumAdvise) => HRESULT.E_NOTIMPL;
    }

    private sealed class PlainDataObject : NativeDataObject, Com.IManagedWrapper<Com.IDataObject>
    {
    }

    /// <summary>
    ///  Native data object that also exposes <see cref="IDataObjectAsyncCapability"/> and records
    ///  how the drop target drives the asynchronous operation.
    /// </summary>
    private sealed class AsyncCapableDataObject(
        bool isAsync,
        HRESULT getAsyncModeResult = default,
        HRESULT startOperationResult = default)
        : NativeDataObject,
        IDataObjectAsyncCapability.Interface,
        Com.IManagedWrapper<Com.IDataObject, IDataObjectAsyncCapability>
    {
        private int _getAsyncModeCalls;
        private int _startOperationCalls;
        private int _endOperationCalls;

        public ManualResetEventSlim Ended { get; } = new();
        public int GetAsyncModeCalls => Volatile.Read(ref _getAsyncModeCalls);
        public int StartOperationCalls => Volatile.Read(ref _startOperationCalls);
        public int EndOperationCalls => Volatile.Read(ref _endOperationCalls);
        public HRESULT EndResult { get; private set; }
        public uint EndEffect { get; private set; }
        public bool EndBindContextWasNull { get; private set; }
        public int EndThreadId { get; private set; }

        public HRESULT SetAsyncMode(BOOL fDoOpAsync) => HRESULT.E_NOTIMPL;

        public HRESULT GetAsyncMode(BOOL* pfIsOpAsync)
        {
            Interlocked.Increment(ref _getAsyncModeCalls);
            *pfIsOpAsync = isAsync;
            return getAsyncModeResult;
        }

        public HRESULT StartOperation(Com.IBindCtx* pbcReserved)
        {
            Interlocked.Increment(ref _startOperationCalls);
            return startOperationResult;
        }

        public HRESULT InOperation(BOOL* pfInAsyncOp)
        {
            *pfInAsyncOp = StartOperationCalls > EndOperationCalls;
            return HRESULT.S_OK;
        }

        public HRESULT EndOperation(HRESULT hResult, Com.IBindCtx* pbcReserved, uint dwEffects)
        {
            EndResult = hResult;
            EndEffect = dwEffects;
            EndBindContextWasNull = pbcReserved is null;
            EndThreadId = Environment.CurrentManagedThreadId;
            Interlocked.Increment(ref _endOperationCalls);
            Ended.Set();
            return HRESULT.S_OK;
        }
    }
}
