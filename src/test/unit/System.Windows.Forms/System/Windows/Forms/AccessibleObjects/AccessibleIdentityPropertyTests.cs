// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using Accessibility;
using Windows.Win32.System.Variant;
using NativeAccessible = Windows.Win32.UI.Accessibility.IAccessible;

namespace System.Windows.Forms.Tests.AccessibleObjects;

/// <summary>
///  Verifies identity-based annotation through the Windows MSAA property service.
/// </summary>
public unsafe partial class AccessibleIdentityPropertyTests
{
    private const int Self = (int)PInvoke.CHILDID_SELF;
    private const int IdentityOffset = 1;
    private const string AnnotatedName = "Annotated \u03A9 label";
    private const int AnnotatedRole = (int)AccessibleRole.PushButton;

    // PROPID_ACC_NAME and PROPID_ACC_ROLE from oleacc.h.
    private static readonly Guid s_nameProperty = new("608D3DF8-8128-4AA7-A428-F55E49267291");
    private static readonly Guid s_roleProperty = new("CB905FF2-7BD1-4C05-B3C8-E6C241364D70");

    /// <summary>
    ///  Identifies how the original identity and the declared length are varied.
    /// </summary>
    public enum IdentityInput
    {
        Empty,
        Truncated,
        Malformed
    }

    [StaFact]
    public void SetAndClearProperties_Sta()
    {
        // A native accessibility client sees both annotations and only the properties named by the clear count are reset.
        Assert.Equal(ApartmentState.STA, Thread.CurrentThread.GetApartmentState());
        WithNativeClient(VerifySetAndClearProperties);
    }

    [Fact]
    public void SetAndClearProperties_Mta()
    {
        // The same annotation and partial clear work when the native property service is called from an MTA.
        RunInMta(() => WithNativeClient(VerifySetAndClearProperties));
    }

    [StaTheory]
    [InlineData(IdentityInput.Empty)]
    [InlineData(IdentityInput.Truncated)]
    [InlineData(IdentityInput.Malformed)]
    public void SetAndClearProperties_NonmatchingIdentity_Sta(IdentityInput input)
    {
        // An empty identity cannot set the annotation, and no invalid identity can clear it.
        Assert.Equal(ApartmentState.STA, Thread.CurrentThread.GetApartmentState());
        WithNativeClient((services, client, identity) => VerifyNonmatchingIdentity(services, client, identity, input));
    }

    [Theory]
    [InlineData(IdentityInput.Empty)]
    [InlineData(IdentityInput.Truncated)]
    [InlineData(IdentityInput.Malformed)]
    public void SetAndClearProperties_NonmatchingIdentity_Mta(IdentityInput input)
    {
        // The native service rejects the same invalid identities from an MTA.
        RunInMta(() =>
            WithNativeClient((services, client, identity) => VerifyNonmatchingIdentity(services, client, identity, input)));
    }

    private static void VerifySetAndClearProperties(IAccPropServices services, NativeAccessible* client, byte[] identity)
    {
        string defaultName = GetName(client);
        int defaultRole = GetRole(client);
        Assert.NotEqual(AnnotatedName, defaultName);
        Assert.NotEqual(AnnotatedRole, defaultRole);

        // The first GUID is outside the passed range, and the last is outside a one-property clear.
        Guid[] properties = [s_roleProperty, s_nameProperty, s_roleProperty];
        uint length = (uint)(identity.Length - IdentityOffset);
        bool nameAnnotated = false;
        bool roleAnnotated = false;
        try
        {
            services.SetPropValue(ref identity[IdentityOffset], length, s_nameProperty, AnnotatedName);
            nameAnnotated = true;
            services.SetPropValue(ref identity[IdentityOffset], length, s_roleProperty, AnnotatedRole);
            roleAnnotated = true;
            Assert.Equal(AnnotatedName, GetName(client));
            Assert.Equal(AnnotatedRole, GetRole(client));

            AssertInvalidArgument(
                () => services.ClearProps(ref identity[IdentityOffset], length, ref properties[1], cProps: 0));
            Assert.Equal(AnnotatedName, GetName(client));
            Assert.Equal(AnnotatedRole, GetRole(client));

            services.ClearProps(ref identity[IdentityOffset], length, ref properties[1], cProps: 1);
            Assert.Equal(defaultName, GetName(client));
            nameAnnotated = false;
            Assert.Equal(AnnotatedRole, GetRole(client));

            services.SetPropValue(ref identity[IdentityOffset], length, s_nameProperty, AnnotatedName);
            nameAnnotated = true;
            Assert.Equal(AnnotatedName, GetName(client));
            services.ClearProps(ref identity[IdentityOffset], length, ref properties[1], cProps: 2);

            string actualName = GetName(client);
            nameAnnotated = actualName != defaultName;
            int actualRole = GetRole(client);
            roleAnnotated = actualRole != defaultRole;
            Assert.Equal(defaultName, actualName);
            Assert.Equal(defaultRole, actualRole);
        }
        finally
        {
            try
            {
                if (nameAnnotated)
                {
                    services.ClearProps(ref identity[IdentityOffset], length, ref properties[1], cProps: 1);
                }
            }
            finally
            {
                if (roleAnnotated)
                {
                    services.ClearProps(ref identity[IdentityOffset], length, ref properties[2], cProps: 1);
                }
            }
        }
    }

    private static void VerifyNonmatchingIdentity(
        IAccPropServices services,
        NativeAccessible* client,
        byte[] identity,
        IdentityInput input)
    {
        byte[] nonmatching = input == IdentityInput.Malformed ? new byte[identity.Length] : identity;
        uint length = (uint)(identity.Length - IdentityOffset);
        uint nonmatchingLength = input switch
        {
            IdentityInput.Empty => 0,
            IdentityInput.Truncated => length - 1,
            IdentityInput.Malformed => length,
            _ => throw new ArgumentOutOfRangeException(nameof(input))
        };

        Guid property = s_nameProperty;
        services.SetPropValue(ref identity[IdentityOffset], length, s_nameProperty, AnnotatedName);
        try
        {
            Assert.Equal(AnnotatedName, GetName(client));

            // Nonempty invalid keys are only passed to ClearProps: the setter can accept keys that cannot be cleared.
            if (input == IdentityInput.Empty)
            {
                AssertInvalidArgument(
                    () => services.SetPropValue(ref nonmatching[IdentityOffset], nonmatchingLength, property, "Wrong target"));
                Assert.Equal(AnnotatedName, GetName(client));
            }

            AssertInvalidArgument(
                () => services.ClearProps(ref nonmatching[IdentityOffset], nonmatchingLength, ref property, cProps: 1));
            Assert.Equal(AnnotatedName, GetName(client));
        }
        finally
        {
            services.ClearProps(ref identity[IdentityOffset], length, ref property, cProps: 1);
        }
    }

    private static void AssertInvalidArgument(Action action)
        => Assert.Equal((int)HRESULT.E_INVALIDARG, Assert.Throws<ArgumentException>(action).HResult);

    private static string GetName(NativeAccessible* client)
    {
        using BSTR name = default;
        client->get_accName((VARIANT)Self, &name).ThrowOnFailure();

        return name.ToString();
    }

    private static int GetRole(NativeAccessible* client)
    {
        using VARIANT role = default;
        client->get_accRole((VARIANT)Self, &role).ThrowOnFailure();
        Assert.Equal(VARENUM.VT_I4, role.vt);

        return (int)role;
    }

    private static void WithNativeClient(AnnotationTest test)
    {
        NativeWindow window = new();
        window.CreateHandle(new CreateParams
        {
            ClassName = "Static",
            Caption = "Native label",
            Style = unchecked((int)WINDOW_STYLE.WS_POPUP)
        });

        try
        {
            using ComScope<NativeAccessible> client = new(null);
            HRESULT result = (HRESULT)AccessibleObjectFromWindow(
                window.Handle,
                unchecked((uint)OBJECT_IDENTIFIER.OBJID_CLIENT),
                IID.Get<NativeAccessible>(),
                client);
            result.ThrowOnFailure();
            Assert.False(client.IsNull);

            object wrapper = Marshal.GetUniqueObjectForIUnknown((nint)client.Value);
            byte[] identity;
            try
            {
                identity = GetIdentity((IAccIdentity)wrapper);
            }
            finally
            {
                Marshal.FinalReleaseComObject(wrapper);
            }

            IAccPropServices services = new CAccPropServicesClass();
            try
            {
                test(services, client.Value, identity);
            }
            finally
            {
                Marshal.ReleaseComObject(services);
            }
        }
        finally
        {
            window.DestroyHandle();
        }
    }

    private static byte[] GetIdentity(IAccIdentity identity)
    {
        nint address = 0;
        try
        {
            identity.GetIdentityString((uint)Self, (nint)(&address), out uint length);
            Assert.NotEqual(nint.Zero, address);
            Assert.True(length > 1);

            // Place the identity at a nonzero offset so the by-ref byte must point to its actual start.
            byte[] buffer = new byte[checked((int)length + IdentityOffset)];
            new ReadOnlySpan<byte>((void*)address, (int)length).CopyTo(buffer.AsSpan(IdentityOffset));

            return buffer;
        }
        finally
        {
            Marshal.FreeCoTaskMem(address);
        }
    }

    private static void RunInMta(Action test)
    {
        Exception? failure = null;
        Thread thread = new(() =>
        {
            try
            {
                Assert.Equal(ApartmentState.MTA, Thread.CurrentThread.GetApartmentState());
                test();
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        })
        {
            IsBackground = true
        };

        thread.SetApartmentState(ApartmentState.MTA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "The MTA test did not finish.");
        if (failure is not null)
        {
            ExceptionDispatchInfo.Throw(failure);
        }
    }

    private delegate void AnnotationTest(IAccPropServices services, NativeAccessible* client, byte[] identity);

    [LibraryImport("oleacc.dll")]
    private static partial int AccessibleObjectFromWindow(nint hwnd, uint objectId, Guid* iid, void** accessible);
}
