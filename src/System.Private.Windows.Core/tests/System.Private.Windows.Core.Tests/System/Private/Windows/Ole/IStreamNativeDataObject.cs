// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Com;

namespace System.Private.Windows.Ole;

/// <summary>
///  A native data object mock that returns data via <see cref="TYMED.TYMED_ISTREAM"/>.
/// </summary>
internal unsafe class IStreamNativeDataObject : NativeDataObjectMock
{
    private readonly Stream _stream;
    private readonly ushort _format;
    private readonly bool _positionAtEnd;
    private readonly bool _allowHGlobalQuery;
    private readonly HRESULT? _readFailureHResult;
    private readonly uint? _maxBytesPerRead;

    public IStreamNativeDataObject(
        Stream stream,
        ushort format,
        bool positionAtEnd = false,
        bool allowHGlobalQuery = false,
        HRESULT? readFailureHResult = null,
        uint? maxBytesPerRead = null)
    {
        _stream = stream;
        _format = format;
        _positionAtEnd = positionAtEnd;
        _allowHGlobalQuery = allowHGlobalQuery;
        _readFailureHResult = readFailureHResult;
        _maxBytesPerRead = maxBytesPerRead;
    }

    public override HRESULT QueryGetData(FORMATETC* pformatetc)
    {
        if (pformatetc is null)
        {
            return HRESULT.DV_E_FORMATETC;
        }

        if (pformatetc->cfFormat != _format)
        {
            return HRESULT.DV_E_FORMATETC;
        }

        if (pformatetc->dwAspect != (uint)DVASPECT.DVASPECT_CONTENT)
        {
            return HRESULT.DV_E_DVASPECT;
        }

        if (pformatetc->lindex != -1)
        {
            return HRESULT.DV_E_LINDEX;
        }

        // Let the exception-switch test proceed past the HGLOBAL probe and exercise the IStream fallback.
        if (pformatetc->tymed != (uint)TYMED.TYMED_ISTREAM
            && !(_allowHGlobalQuery && pformatetc->tymed == (uint)TYMED.TYMED_HGLOBAL))
        {
            return HRESULT.DV_E_TYMED;
        }

        return HRESULT.S_OK;
    }

    public override HRESULT GetData(FORMATETC* pformatetcIn, STGMEDIUM* pmedium)
    {
        HRESULT result = QueryGetData(pformatetcIn);
        if (result.Failed)
        {
            return result;
        }

        if (pmedium is null)
        {
            return HRESULT.E_POINTER;
        }

        // Reset stream position for each GetData call
        _stream.Position = _positionAtEnd ? _stream.Length : 0;

        // Create a ComManagedStream wrapper
        IStream.Interface comStream = new ComManagedStream(_stream);
        if (_readFailureHResult.HasValue || _maxBytesPerRead.HasValue)
        {
            comStream = new ReadBehaviorStream(comStream, _readFailureHResult, _maxBytesPerRead);
        }

        // Return the IStream pointer in the STGMEDIUM
        // Note: hGlobal is a union with pstm in STGMEDIUM
        pmedium->hGlobal = (HGLOBAL)(nint)ComHelpers.GetComPointer<IStream>(comStream);
        pmedium->tymed = TYMED.TYMED_ISTREAM;
        pmedium->pUnkForRelease = null;

        return HRESULT.S_OK;
    }

    /// <summary>
    ///  An IStream test double that can return a failed read HRESULT or a short successful read.
    /// </summary>
#if NET
     private sealed partial class ReadBehaviorStream : IManagedWrapper<IStream, ISequentialStream> { }
#endif

    private sealed unsafe partial class ReadBehaviorStream : IStream.Interface
    {
        private readonly IStream.Interface _inner;
        private readonly HRESULT? _readFailureHResult;
        private readonly uint? _maxBytesPerRead;

        public ReadBehaviorStream(IStream.Interface inner, HRESULT? readFailureHResult, uint? maxBytesPerRead)
        {
            _inner = inner;
            _readFailureHResult = readFailureHResult;
            _maxBytesPerRead = maxBytesPerRead;
        }

        HRESULT IStream.Interface.Clone(IStream** ppstm) => _inner.Clone(ppstm);
        HRESULT IStream.Interface.Commit(uint grfCommitFlags) => _inner.Commit(grfCommitFlags);
        HRESULT IStream.Interface.CopyTo(IStream* pstm, ulong cb, ulong* pcbRead, ulong* pcbWritten) => _inner.CopyTo(pstm, cb, pcbRead, pcbWritten);

        HRESULT ISequentialStream.Interface.Read(void* pv, uint cb, uint* pcbRead)
        {
            if (_readFailureHResult is HRESULT failureHResult)
            {
                if (pcbRead is not null)
                {
                    *pcbRead = 0;
                }

                return failureHResult;
            }

            uint bytesToRead = _maxBytesPerRead is uint maxBytesPerRead
                ? Math.Min(cb, maxBytesPerRead)
                : cb;
            return _inner.Read(pv, bytesToRead, pcbRead);
        }

        HRESULT IStream.Interface.Read(void* pv, uint cb, uint* pcbRead)
            => ((ISequentialStream.Interface)this).Read(pv, cb, pcbRead);

        HRESULT IStream.Interface.Seek(long dlibMove, SeekOrigin dwOrigin, ulong* plibNewPosition)
            => _inner.Seek(dlibMove, dwOrigin, plibNewPosition);

        HRESULT IStream.Interface.SetSize(ulong libNewSize) => _inner.SetSize(libNewSize);
        HRESULT IStream.Interface.Stat(STATSTG* pstatstg, uint grfStatFlag) => _inner.Stat(pstatstg, grfStatFlag);
        HRESULT IStream.Interface.LockRegion(ulong libOffset, ulong cb, uint dwLockType) => _inner.LockRegion(libOffset, cb, dwLockType);
        HRESULT IStream.Interface.Revert() => _inner.Revert();
        HRESULT IStream.Interface.UnlockRegion(ulong libOffset, ulong cb, uint dwLockType) => _inner.UnlockRegion(libOffset, cb, dwLockType);

        HRESULT ISequentialStream.Interface.Write(void* pv, uint cb, uint* pcbWritten)
            => _inner.Write(pv, cb, pcbWritten);

        HRESULT IStream.Interface.Write(void* pv, uint cb, uint* pcbWritten)
            => ((ISequentialStream.Interface)this).Write(pv, cb, pcbWritten);
    }

    protected override void Dispose(bool disposing) => _stream.Dispose();
}
