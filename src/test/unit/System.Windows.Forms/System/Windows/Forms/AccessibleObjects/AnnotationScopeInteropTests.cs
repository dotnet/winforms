// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.InteropServices;
using Accessibility;
using IAccessible = Accessibility.IAccessible;

namespace System.Windows.Forms.Tests.AccessibleObjects;

/// <summary>
///  Verifies the annotation scope values and their effect on native MSAA clients.
/// </summary>
public partial class AnnotationScopeInteropTests
{
    private const string AnnotatedName = "Annotated name";
    private static readonly Guid s_nameProperty = new("608D3DF8-8128-4AA7-A428-F55E49267291"); // PROPID_ACC_NAME

    [Fact]
    public void AnnoScope_Values_MatchNativeContract()
    {
        // These values are passed as a 32-bit enum to the native annotation service.
        Assert.Equal(typeof(int), Enum.GetUnderlyingType(typeof(AnnoScope)));
        Assert.Equal(0, (int)AnnoScope.ANNO_THIS);
        Assert.Equal(1, (int)AnnoScope.ANNO_CONTAINER);
    }

    [WinFormsTheory]
    [InlineData(AnnoScope.ANNO_THIS, false)]
    [InlineData(AnnoScope.ANNO_CONTAINER, true)]
    public unsafe void SetPropServer_Scope_ControlsWhetherChildIsAnnotated(AnnoScope scope, bool annotatesChild)
    {
        // The list itself is annotated in either scope; its native MSAA child is annotated only in container scope.
        // Other tests may already have registered the WinForms list-box class in this process.
        using ListBox control = new();
        _ = control.Handle;

        NativeWindow listBox = new();
        listBox.CreateHandle(new CreateParams { ClassName = PInvoke.WC_LISTBOX });
        try
        {
            VerifyAnnotationScope(listBox, scope, annotatesChild);
        }
        finally
        {
            listBox.DestroyHandle();
        }
    }

    private static unsafe void VerifyAnnotationScope(NativeWindow listBox, AnnoScope scope, bool annotatesChild)
    {
        const int Self = (int)PInvoke.CHILDID_SELF;
        const int FirstChild = 1;
        const string ChildName = "Native list item";

        Assert.Equal(0, (int)PInvokeCore.SendMessage(listBox, PInvoke.LB_ADDSTRING, 0, ChildName));
        IAccessible accessible = GetAccessible(listBox.Handle);
        byte* identity = null;
        try
        {
            Assert.NotEqual(AnnotatedName, accessible.get_accName(Self));
            Assert.Equal(ChildName, accessible.get_accName(FirstChild));

            var identitySource = (IAccIdentity)accessible;
            identitySource.GetIdentityString(Self, (nint)(&identity), out uint length);
            Assert.True(identity is not null && length > 0);

            IAccPropServices services = new CAccPropServicesClass();
            try
            {
                Guid property = s_nameProperty;
                services.SetPropServer(ref *identity, length, ref property, 1, new NamePropertyServer(), scope);
                try
                {
                    // Get the client-facing proxy after registration so Oleacc can apply the annotation.
                    IAccessible annotated = GetAccessible(listBox.Handle);
                    try
                    {
                        Assert.Equal(AnnotatedName, annotated.get_accName(Self));
                        Assert.Equal(annotatesChild ? AnnotatedName : ChildName, annotated.get_accName(FirstChild));
                    }
                    finally
                    {
                        Marshal.ReleaseComObject(annotated);
                    }
                }
                finally
                {
                    services.ClearProps(ref *identity, length, ref property, 1);
                }
            }
            finally
            {
                Marshal.ReleaseComObject(services);
            }
        }
        finally
        {
            Marshal.FreeCoTaskMem((nint)identity);
            Marshal.ReleaseComObject(accessible);
        }
    }

    private static IAccessible GetAccessible(nint window)
    {
        Guid iid = typeof(IAccessible).GUID;
        HRESULT result = (HRESULT)AccessibleObjectFromWindow(
            window, unchecked((uint)OBJECT_IDENTIFIER.OBJID_CLIENT), in iid, out nint accessible);
        result.ThrowOnFailure();

        try
        {
            return (IAccessible)Marshal.GetObjectForIUnknown(accessible);
        }
        finally
        {
            Marshal.Release(accessible);
        }
    }

    [LibraryImport("oleacc.dll")]
    private static partial int AccessibleObjectFromWindow(nint window, uint objectId, in Guid iid, out nint accessible);

    /// <summary>
    ///  Supplies the same name to every element for which Oleacc invokes the callback.
    /// </summary>
    [ComVisible(true)]
    [ClassInterface(ClassInterfaceType.None)]
    public sealed class NamePropertyServer : IAccPropServer
    {
        public void GetPropValue(ref byte pIDString, uint dwIDStringLen, Guid idProp, out object pvarValue, out int pfHasProp)
        {
            pvarValue = AnnotatedName;
            pfHasProp = 1;
        }
    }
}
