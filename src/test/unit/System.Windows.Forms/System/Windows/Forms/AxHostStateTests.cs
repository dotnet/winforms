// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using AxWMPLib;
using Windows.Win32.System.Com;
using Windows.Win32.System.Ole;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests the persisted state consumed by generated ActiveX hosts.
/// </summary>
[Collection("Sequential")] // The suite shares the native WebBrowser fixture with AxHostActivationTests.
public unsafe partial class AxHostStateTests
{
    private static readonly Guid s_webBrowserClsid = new("8856f961-340a-11d0-a96b-00c04fd705a2");

    // Scenario: a designer's version-one state retains its storage kind, license and persisted bytes.
    [Fact]
    public void StateConverter_LegacyStreamInitBytes_RoundTrip()
    {
        byte[] encoded =
        [
            1, 0, 0, 0,    // Legacy StreamInit storage type.
            1, 0, 0, 0,    // Version.
            1,             // Manual update.
            2, 0, 0, 0,    // License length in characters.
            0x4B, 0x31,    // "K1".
            0, 0, 0, 0,    // No extension records.
            3, 0, 0, 0,    // Length of the native stream.
            0x10, 0x00, 0xFE
        ];

        AxHost.StateConverter converter = new();
        using var state = Assert.IsType<AxHost.State>(converter.ConvertFrom(encoded));

        Assert.Equal(AxHost.StorageType.StreamInit, state.Type);
        Assert.True(state.ManualUpdate);
        Assert.Equal("K1", state.LicenseKey);
        using var stream = state.GetStream();
        Assert.True(ComHelpers.TryGetObjectForIUnknown(stream, out ComManagedStream? managedStream));
        byte[] data = new byte[3];
        managedStream.GetDataStream().ReadExactly(data);
        Assert.Equal(new byte[] { 0x10, 0x00, 0xFE }, data);
        Assert.Equal(encoded, Assert.IsType<byte[]>(converter.ConvertTo(state, typeof(byte[]))));
    }

    // Scenario: a truncated binary header cannot be converted into an apparently usable designer state.
    [Theory]
    [InlineData(3)]  // Storage type.
    [InlineData(8)]  // Manual update flag.
    [InlineData(20)] // Native stream length.
    public void StateConverter_TruncatedHeader_ThrowsEndOfStreamException(int byteCount)
    {
        AxHost.StateConverter converter = new();

        Assert.Throws<EndOfStreamException>(() => converter.ConvertFrom(new byte[byteCount]));
    }

    // Scenario: an OLE RGB property keeps its channel order when loaded and saved.
    [Fact]
    public void OleColor_ExplicitRgb_PreservesChannels()
    {
        const uint OleColor = 0x00_33_22_11;
        Color color = StateHost.FromOleColor(OleColor);

        Assert.Equal(Color.FromArgb(0x11, 0x22, 0x33), color);
        Assert.Equal(OleColor, StateHost.ToOleColor(color));
    }

    // Scenario: an OLE system color keeps its symbolic identity rather than baking in the current palette.
    [Fact]
    public void OleColor_SystemColor_PreservesIdentity()
    {
        const uint OleControlColor = 0x8000_000F;
        Color color = StateHost.FromOleColor(OleControlColor);

        Assert.Equal(SystemColors.Control, color);
        Assert.Equal(OleControlColor, StateHost.ToOleColor(color));
    }

    // Scenario: a generated wrapper rejects property access before attaching its native interfaces.
    [WinFormsTheory]
    [BoolData]
    public void AxHost_GeneratedPropertyAccessBeforeActivation_ThrowsInvalidActiveXStateException(bool set)
    {
        using AxWindowsMediaPlayer control = new();

        AxHost.InvalidActiveXStateException exception = set
            ? Assert.Throws<AxHost.InvalidActiveXStateException>(() => control.URL = string.Empty)
            : Assert.Throws<AxHost.InvalidActiveXStateException>(() => control.URL);

        Assert.Equal(
            string.Format(set ? SR.AXInvalidPropertySet : SR.AXInvalidPropertyGet, nameof(control.URL)),
            exception.ToString());
        Assert.Null(control.GetOcx());
        Assert.False(control.IsHandleCreated);
    }

    // Scenario: the host restores the stream with its client site already set only when the control requires it.
    [WinFormsTheory]
    [BoolData]
    public void AxHost_SlowActivate_RestoresStreamInClientSiteOrder(bool clientSiteFirst)
    {
        const int PersistedValue = 0x5142_3324;
        using StateHost host = new(Guid.Empty);
        host.OcxState = CreateStreamInitState(PersistedValue);
        using SiteAwareControl nativeControl = new();

        host.TestAccessor.Dynamic._instance = nativeControl;
        try
        {
            host.TestAccessor.Dynamic._miscStatusBits = clientSiteFirst
                ? OLEMISC.OLEMISC_SETCLIENTSITEFIRST
                : (OLEMISC)0;
            host.TestAccessor.Dynamic.SlowActivate();
        }
        finally
        {
            // This managed double is not a native RCW that AxHost can release.
            host.TestAccessor.Dynamic._instance = null;
        }

        Assert.Equal(1, nativeControl.SetClientSiteCalls);
        Assert.Equal(1, nativeControl.LoadCalls);
        Assert.Equal(clientSiteFirst, nativeControl.HadClientSiteAtLoad);
        Assert.Equal(PersistedValue, nativeControl.PersistedValue);
    }

    // Scenario: a fresh generated host reads a saved native property during initialization.
    [WinFormsFact]
    public void AxHost_OcxState_AssignedBeforeEndInit_RestoresNativeProperty()
    {
        string expectedUrl = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.wma");
        AxHost.StateConverter converter = new();
        byte[] bytes;
        using (Form sourceForm = new())
        using (AxWindowsMediaPlayer source = new())
        {
            source.BeginInit();
            sourceForm.Controls.Add(source);
            source.EndInit();
            Assert.NotEqual(expectedUrl, source.URL);
            source.settings.autoStart = false;
            source.URL = expectedUrl;
            Assert.Equal(expectedUrl, source.URL);

            bytes = Assert.IsType<byte[]>(converter.ConvertTo(source.OcxState, typeof(byte[])));
        }

        using var restored = Assert.IsType<AxHost.State>(converter.ConvertFrom(bytes));
        using Form targetForm = new();
        using AxWindowsMediaPlayer target = new();
        target.BeginInit();
        target.OcxState = restored;
        Assert.Null(target.GetOcx());
        Assert.False(target.IsHandleCreated);
        targetForm.Controls.Add(target);

        target.EndInit();

        Assert.True(target.IsHandleCreated);
        Assert.Equal(expectedUrl, target.URL);
    }

    // Scenario: designer state saves a runtime key and a fresh host supplies it to the native class factory.
    // A different key from the same state format fails instead of falling back to unlicensed creation.
    [WinFormsTheory]
    [BoolData]
    public void AxHost_OcxState_RestoresRuntimeLicense(bool validLicense)
    {
        const uint RegclsMultipleUse = 1;
        const string RejectedKey = "runtime-key";
        Guid clsid = Guid.NewGuid();
        LicensedFactory factory = new();
        using var factoryIdentity = ComHelpers.GetComScope<IUnknown>(factory);
        uint registration;
        HRESULT result = (HRESULT)CoRegisterClassObject(
            &clsid, factoryIdentity, CLSCTX.CLSCTX_INPROC_SERVER, RegclsMultipleUse, &registration);
        result.ThrowOnFailure();

        try
        {
            using StateHost source = new(clsid);
            source.CreateControl();
            AxHost.State saved = Assert.IsType<AxHost.State>(source.OcxState);
            Assert.Equal(LicensedFactory.RuntimeKey, saved.LicenseKey);
            Assert.Equal(1, factory.UnlicensedCreations);
            Assert.Equal(1, factory.KeyRequests);

            AxHost.StateConverter converter = new();
            byte[] bytes = Assert.IsType<byte[]>(converter.ConvertTo(saved, typeof(byte[])));
            if (!validLicense)
            {
                // Replace only the first ASCII character of the stored key; leave the native payload intact.
                const int LicenseOffset = (3 * sizeof(int)) + sizeof(bool);
                Assert.Equal((byte)LicensedFactory.RuntimeKey[0], bytes[LicenseOffset]);
                bytes[LicenseOffset] = (byte)RejectedKey[0];
            }

            using var restored = Assert.IsType<AxHost.State>(converter.ConvertFrom(bytes));
            using StateHost target = new(clsid) { OcxState = restored };
            Assert.Null(target.GetOcx());
            Assert.False(target.IsHandleCreated);

            if (validLicense)
            {
                target.CreateControl();
                Assert.True(target.IsHandleCreated);
                object? ocx = target.GetOcx();
                Assert.NotNull(ocx);
                Assert.True(Marshal.IsComObject(ocx));
                Assert.NotSame(source.GetOcx(), ocx);
            }
            else
            {
                LicenseException exception = Assert.Throws<LicenseException>(target.CreateControl);
                Assert.Equal(typeof(StateHost), exception.LicensedType);
                Assert.Null(target.GetOcx());
                Assert.False(target.IsHandleCreated);
            }

            Assert.Equal(1, factory.LicensedCreations);
            Assert.Equal(1, factory.UnlicensedCreations);
            Assert.Equal(1, factory.KeyRequests);
            Assert.Equal(validLicense ? LicensedFactory.RuntimeKey : RejectedKey, factory.SuppliedKey);
        }
        finally
        {
            ((HRESULT)CoRevokeClassObject(registration)).ThrowOnFailure();
        }
    }

    // Scenario: an already-running OCX rejects state of another storage kind and retains its previous state.
    [WinFormsFact]
    public void AxHost_OcxState_IncompatibleStorageAfterActivation_ThrowsInvalidOperationException()
    {
        using StateHost host = new(s_webBrowserClsid);
        host.CreateControl();
        AxHost.State original = Assert.IsType<AxHost.State>(host.OcxState);
        object? ocx = host.GetOcx();
        Assert.NotNull(ocx);
        using AxHost.State incompatible = new(new AxHost.PropertyBagStream());
        Assert.NotEqual(original.Type, incompatible.Type);

        using (NoAssertContext context = new())
        {
            Assert.Equal(SR.AXOcxStateLoaded, Assert.Throws<InvalidOperationException>(() => host.OcxState = incompatible).Message);
        }

        Assert.Same(original, host.OcxState);
        Assert.Same(ocx, host.GetOcx());
        Assert.True(host.IsHandleCreated);
    }

    private static AxHost.State CreateStreamInitState(int value)
    {
        using MemoryStream stream = new();
        using BinaryWriter writer = new(stream, Encoding.UTF8, leaveOpen: true);
        writer.Write(sizeof(int));
        writer.Write(value);
        stream.Position = 0;

        return new AxHost.State(stream, storageType: 1, manualUpdate: false, licKey: null);
    }

    [LibraryImport("ole32.dll")]
    private static partial int CoRegisterClassObject(
        Guid* clsid, IUnknown* factory, CLSCTX classContext, uint flags, uint* registration);

    [LibraryImport("ole32.dll")]
    private static partial int CoRevokeClassObject(uint registration);

    /// <summary>
    ///  Exposes the conversions used by generated ActiveX hosts.
    /// </summary>
    private sealed class StateHost(Guid clsid) : AxHost(clsid.ToString("D"))
    {
        public static Color FromOleColor(uint value) => GetColorFromOleColor(value);

        public static uint ToOleColor(Color value) => GetOleColorFromColor(value);
    }

    /// <summary>
    ///  Records when the host supplies the site relative to loading the persisted stream.
    /// </summary>
    private sealed class SiteAwareControl : Control, IOleObject.Interface, IPersistStreamInit.Interface
    {
        private bool _hasClientSite;

        public int SetClientSiteCalls { get; private set; }

        public int LoadCalls { get; private set; }

        public bool HadClientSiteAtLoad { get; private set; }

        public int? PersistedValue { get; private set; }

        HRESULT IOleObject.Interface.SetClientSite(IOleClientSite* clientSite)
        {
            SetClientSiteCalls++;
            _hasClientSite = clientSite is not null;
            return _hasClientSite ? HRESULT.S_OK : HRESULT.E_POINTER;
        }

        HRESULT IPersistStreamInit.Interface.Load(IStream* stream)
        {
            LoadCalls++;
            HadClientSiteAtLoad = _hasClientSite;
            int value = 0;
            uint read;
            HRESULT result = stream->Read(&value, sizeof(int), &read);
            if (result.Failed || read != sizeof(int))
            {
                return result.Failed ? result : HRESULT.E_FAIL;
            }

            PersistedValue = value;
            return HRESULT.S_OK;
        }
    }

    /// <summary>
    ///  Provides a process-local license gate for the native WebBrowser control used by the suite.
    /// </summary>
    private sealed class LicensedFactory : IClassFactory2.Interface, IClassFactory.Interface
    {
        private const int ClassENotLicensed = unchecked((int)0x80040112);

        public const string RuntimeKey = "Runtime-key";

        public int KeyRequests { get; private set; }

        public int LicensedCreations { get; private set; }

        public int UnlicensedCreations { get; private set; }

        public string? SuppliedKey { get; private set; }

        public HRESULT CreateInstance(IUnknown* outer, Guid* iid, void** instance)
        {
            UnlicensedCreations++;
            return CreateBrowser(outer, iid, instance);
        }

        public HRESULT LockServer(BOOL @lock) => HRESULT.S_OK;

        public HRESULT GetLicInfo(LICINFO* info)
        {
            info->fRuntimeKeyAvail = true;
            info->fLicVerified = true;
            return HRESULT.S_OK;
        }

        public HRESULT RequestLicKey(uint reserved, BSTR* key)
        {
            KeyRequests++;
            *key = new BSTR(RuntimeKey);
            return HRESULT.S_OK;
        }

        public HRESULT CreateInstanceLic(IUnknown* outer, IUnknown* reserved, Guid* iid, BSTR key, void** instance)
        {
            LicensedCreations++;
            SuppliedKey = key.ToString();
            if (SuppliedKey != RuntimeKey)
            {
                *instance = null;
                return (HRESULT)ClassENotLicensed;
            }

            return CreateBrowser(outer, iid, instance);
        }

        private static HRESULT CreateBrowser(IUnknown* outer, Guid* iid, void** instance)
        {
            Guid browserClsid = s_webBrowserClsid;
            return PInvokeCore.CoCreateInstance(&browserClsid, outer, CLSCTX.CLSCTX_INPROC_SERVER, iid, instance);
        }
    }
}
