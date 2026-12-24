// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests mapping native window handles back to their owning controls through
///  <see cref="Control.FromHandle(IntPtr)"/> and <see cref="Control.FromChildHandle(IntPtr)"/>.
/// </summary>
public class ControlHandleMappingTests
{
    // Scenario: in a parent/child/grandchild control hierarchy, every control's own handle maps to that
    // control itself, and FromChildHandle stops at the nearest owner instead of returning an ancestor.
    [WinFormsFact]
    public void Control_FromHandle_NestedControls_ReturnDirectOwner()
    {
        using Control parent = new();
        using Control child = new() { Parent = parent };
        using Control grandchild = new() { Parent = child };
        IntPtr parentHandle = parent.Handle;
        IntPtr childHandle = child.Handle;
        IntPtr grandchildHandle = grandchild.Handle;
        Assert.Equal(childHandle, (IntPtr)PInvoke.GetParent((HWND)grandchildHandle));

        Assert.Same(parent, Control.FromHandle(parentHandle));
        Assert.Same(child, Control.FromHandle(childHandle));
        Assert.Same(grandchild, Control.FromHandle(grandchildHandle));
        Assert.Same(parent, Control.FromChildHandle(parentHandle));
        Assert.Same(child, Control.FromChildHandle(childHandle));
        Assert.Same(grandchild, Control.FromChildHandle(grandchildHandle));
    }

    // Scenario: raw native windows nested one and two levels below a control have no direct owner, so
    // FromHandle returns null, while FromChildHandle walks the parent chain to the nearest owning control
    // (the child control, not the outer parent). Once the native windows are destroyed, both return null.
    [WinFormsFact]
    public void Control_FromChildHandle_NativeDescendants_ReturnNearestOwningControl()
    {
        using Control parent = new();
        using Control child = new() { Parent = parent };
        NativeWindow nativeChild = new();
        NativeWindow nativeGrandchild = new();
        NativeWindow nativeUnderParent = new();
        try
        {
            nativeChild.CreateHandle(CreateChildParams(child.Handle));
            nativeGrandchild.CreateHandle(CreateChildParams(nativeChild.Handle));
            nativeUnderParent.CreateHandle(CreateChildParams(parent.Handle));
            IntPtr nativeChildHandle = nativeChild.Handle;
            IntPtr nativeGrandchildHandle = nativeGrandchild.Handle;
            Assert.Equal(nativeChildHandle, (IntPtr)PInvoke.GetParent((HWND)nativeGrandchildHandle));

            Assert.Null(Control.FromHandle(nativeChildHandle));
            Assert.Null(Control.FromHandle(nativeGrandchildHandle));
            Assert.Null(Control.FromHandle(nativeUnderParent.Handle));
            Assert.Same(child, Control.FromChildHandle(nativeChildHandle));
            Assert.Same(child, Control.FromChildHandle(nativeGrandchildHandle));
            Assert.Same(parent, Control.FromChildHandle(nativeUnderParent.Handle));

            // Destroying the native child also destroys its native child window.
            nativeChild.DestroyHandle();
            Assert.Equal(IntPtr.Zero, nativeGrandchild.Handle);
            Assert.False(PInvoke.IsWindow((HWND)nativeGrandchildHandle));
            Assert.Null(Control.FromHandle(nativeChildHandle));
            Assert.Null(Control.FromChildHandle(nativeChildHandle));
            Assert.Null(Control.FromHandle(nativeGrandchildHandle));
            Assert.Null(Control.FromChildHandle(nativeGrandchildHandle));
        }
        finally
        {
            nativeGrandchild.DestroyHandle();
            nativeChild.DestroyHandle();
            nativeUnderParent.DestroyHandle();
        }
    }

    // Scenario: when extra NativeWindow subclasses are attached to a control's handle, the handle table
    // reports the newest subclass, yet FromHandle and FromChildHandle still find the control by walking the
    // subclass chain. Releasing the subclasses, newest first or oldest first, keeps the mapping intact.
    [WinFormsTheory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    public void Control_FromHandle_SubclassedControlHandle_ReturnsControl(int subclassCount, bool releaseOldestFirst)
    {
        using Control control = new();
        IntPtr handle = control.Handle;
        NativeWindow[] subclasses = new NativeWindow[subclassCount];
        try
        {
            for (int i = 0; i < subclassCount; i++)
            {
                subclasses[i] = new NativeWindow();
                subclasses[i].AssignHandle(handle);
            }

            Assert.Same(subclasses[^1], NativeWindow.FromHandle(handle));
            Assert.Same(control, Control.FromHandle(handle));
            Assert.Same(control, Control.FromChildHandle(handle));

            for (int i = 0; i < subclassCount; i++)
            {
                NativeWindow subclass = subclasses[releaseOldestFirst ? i : subclassCount - 1 - i];
                subclass.ReleaseHandle();
                Assert.Equal(IntPtr.Zero, subclass.Handle);
                Assert.Same(control, Control.FromHandle(handle));
                Assert.Same(control, Control.FromChildHandle(handle));
            }

            Assert.IsType<Control.ControlNativeWindow>(NativeWindow.FromHandle(handle));
            Assert.True(PInvoke.IsWindow((HWND)handle));
        }
        finally
        {
            foreach (NativeWindow subclass in subclasses)
            {
                subclass?.ReleaseHandle();
            }
        }
    }

    // Scenario: destroying a control's handle while a NativeWindow subclass is still attached releases the
    // subclass as well, and the stale handle no longer maps to the control.
    [WinFormsFact]
    public void Control_FromHandle_SubclassedControlHandleDestroyed_ReturnsNull()
    {
        using SubControl control = new();
        IntPtr handle = control.Handle;
        NativeWindow subclass = new();
        try
        {
            subclass.AssignHandle(handle);
            Assert.Same(control, Control.FromHandle(handle));

            control.DestroyHandle();

            Assert.False(control.IsHandleCreated);
            Assert.Equal(IntPtr.Zero, subclass.Handle);
            Assert.Null(NativeWindow.FromHandle(handle));
            Assert.Null(Control.FromHandle(handle));
            Assert.Null(Control.FromChildHandle(handle));
        }
        finally
        {
            subclass.ReleaseHandle();
        }
    }

    // Scenario: a raw native child window that is itself subclassed by another NativeWindow has a chain made
    // only of non-control windows, so FromHandle returns null without manufacturing a control, while
    // FromChildHandle still resolves the owning control through the parent window.
    [WinFormsFact]
    public void Control_FromHandle_SubclassedNativeChild_ReturnsNullAndFromChildHandleReturnsOwner()
    {
        using Control control = new();
        NativeWindow nativeChild = new();
        NativeWindow subclass = new();
        try
        {
            nativeChild.CreateHandle(CreateChildParams(control.Handle));
            IntPtr handle = nativeChild.Handle;
            subclass.AssignHandle(handle);
            Assert.Same(subclass, NativeWindow.FromHandle(handle));

            Assert.Null(Control.FromHandle(handle));
            Assert.Same(control, Control.FromChildHandle(handle));

            subclass.ReleaseHandle();
            Assert.Same(nativeChild, NativeWindow.FromHandle(handle));
            Assert.Null(Control.FromHandle(handle));
            Assert.Same(control, Control.FromChildHandle(handle));
        }
        finally
        {
            subclass.ReleaseHandle();
            nativeChild.DestroyHandle();
        }
    }

    // Scenario: a popup window owned by a form is not a child of it; FromChildHandle follows parent windows
    // only, so neither lookup resolves the owning form.
    [WinFormsFact]
    public void Control_FromChildHandle_OwnedPopup_ReturnsNull()
    {
        using Form owner = new();
        NativeWindow popup = new();
        try
        {
            popup.CreateHandle(new CreateParams
            {
                Style = unchecked((int)WINDOW_STYLE.WS_POPUP),
                Parent = owner.Handle
            });
            HWND popupHandle = (HWND)popup.Handle;
            Assert.Equal(owner.Handle, (IntPtr)PInvoke.GetWindow(popupHandle, GET_WINDOW_CMD.GW_OWNER));

            Assert.Null(Control.FromHandle(popupHandle));
            Assert.Null(Control.FromChildHandle(popupHandle));
            Assert.Same(owner, Control.FromHandle(owner.Handle));
        }
        finally
        {
            popup.DestroyHandle();
        }
    }

    // Scenario: live native windows below a control that no NativeWindow tracks any more (their wrappers were
    // released without destroying them) are unknown to FromHandle, yet FromChildHandle keeps walking through
    // two such unregistered levels to the owning control.
    [WinFormsFact]
    public void Control_FromChildHandle_UnregisteredNativeDescendants_ReturnOwningControl()
    {
        using Control control = new();
        NativeWindow nativeChild = new();
        NativeWindow nativeGrandchild = new();
        HWND childHandle = HWND.Null;
        HWND grandchildHandle = HWND.Null;
        try
        {
            nativeChild.CreateHandle(CreateChildParams(control.Handle));
            childHandle = (HWND)nativeChild.Handle;
            nativeGrandchild.CreateHandle(CreateChildParams(childHandle));
            grandchildHandle = (HWND)nativeGrandchild.Handle;

            nativeGrandchild.ReleaseHandle();
            nativeChild.ReleaseHandle();

            Assert.True(PInvoke.IsWindow(childHandle));
            Assert.True(PInvoke.IsWindow(grandchildHandle));
            Assert.Null(NativeWindow.FromHandle(childHandle));
            Assert.Null(NativeWindow.FromHandle(grandchildHandle));
            Assert.Null(Control.FromHandle(childHandle));
            Assert.Null(Control.FromHandle(grandchildHandle));
            Assert.Same(control, Control.FromChildHandle(childHandle));
            Assert.Same(control, Control.FromChildHandle(grandchildHandle));
        }
        finally
        {
            nativeGrandchild.DestroyHandle();
            nativeChild.DestroyHandle();

            // The released windows are no longer owned by a NativeWindow, so destroy them directly.
            if (!childHandle.IsNull && PInvoke.IsWindow(childHandle))
            {
                PInvoke.DestroyWindow(childHandle);
            }
        }
    }

    private static CreateParams CreateChildParams(IntPtr parent) => new()
    {
        Style = (int)WINDOW_STYLE.WS_CHILD,
        Parent = parent
    };

    private sealed class SubControl : Control
    {
        public new void DestroyHandle() => base.DestroyHandle();
    }
}
