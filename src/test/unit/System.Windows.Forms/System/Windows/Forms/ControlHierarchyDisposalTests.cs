// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;
using System.Runtime.InteropServices;
using Windows.Win32.System.Threading;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests disposal of control hierarchies and their native resources.
/// </summary>
[Collection(nameof(ControlHierarchyDisposalTests))]
[CollectionDefinition(nameof(ControlHierarchyDisposalTests), DisableParallelization = true)]
public class ControlHierarchyDisposalTests
{
    [DllImport("gdi32.dll")]
    private static extern int GdiFlush();

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern int SetPropW(IntPtr window, string name, IntPtr data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern IntPtr GetPropW(IntPtr window, string name);

    // Scenario: disposing a hierarchy disposes descendants exactly once and destroys their windows,
    // including when a hidden descendant has no window.
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Control_Dispose_Hierarchy_DisposesDescendantsAndDestroysWindows(bool createHandles)
    {
        using Control parent = new();
        using Control child = new() { Parent = parent };
        using Control grandchild = new() { Parent = child };
        using Control hidden = new() { Parent = grandchild, Visible = false };
        using Control sibling = new() { Parent = parent };
        Control[] controls = [parent, child, grandchild, sibling, hidden];
        int[] disposed = new int[controls.Length];
        int[] destroyed = new int[controls.Length];
        IntPtr[] handles = new IntPtr[controls.Length - 1];
        string propertyName = $"ControlHierarchyDisposalTests-{Guid.NewGuid():N}";
        IntPtr propertyValue = (IntPtr)1;

        for (int i = 0; i < controls.Length; i++)
        {
            int index = i;
            controls[i].Disposed += (sender, e) => disposed[index]++;
            controls[i].HandleDestroyed += (sender, e) => destroyed[index]++;
            Assert.False(controls[i].IsHandleCreated);
        }

        if (createHandles)
        {
            for (int i = 0; i < handles.Length; i++)
            {
                if (!controls[i].IsHandleCreated)
                {
                    _ = controls[i].Handle;
                }

                Assert.True(controls[i].IsHandleCreated);
                handles[i] = controls[i].Handle;
                Assert.True(PInvoke.IsWindow((HWND)handles[i]));
                Assert.NotEqual(0, SetPropW(handles[i], propertyName, propertyValue));
                Assert.Equal(propertyValue, GetPropW(handles[i], propertyName));
            }

            Assert.False(hidden.IsHandleCreated);
        }

        parent.Dispose();

        if (createHandles)
        {
            // A unique window property distinguishes the original window from a reused HWND.
            foreach (IntPtr handle in handles)
            {
                Assert.Equal(IntPtr.Zero, GetPropW(handle, propertyName));
            }
        }

        for (int i = 0; i < controls.Length; i++)
        {
            Assert.True(controls[i].IsDisposed);
            Assert.False(controls[i].IsHandleCreated);
            Assert.Null(controls[i].Parent);
            Assert.Empty(controls[i].Controls);
            Assert.Equal(1, disposed[i]);
            Assert.Equal(createHandles && i < handles.Length ? 1 : 0, destroyed[i]);
        }

        parent.Dispose();

        for (int i = 1; i < controls.Length; i++)
        {
            Assert.Equal(1, disposed[i]);
            Assert.Equal(createHandles && i < handles.Length ? 1 : 0, destroyed[i]);
        }

        Assert.Equal(createHandles ? 1 : 0, destroyed[0]);
    }

    // Scenario: a child removed before its former parent is disposed stays alive and can still
    // use its window; disposal remains the caller's responsibility.
    [WinFormsFact]
    public void Control_Dispose_Parent_DoesNotDisposeRemovedChild()
    {
        using Control parent = new();
        using Control child = new() { Parent = parent };
        _ = parent.Handle;
        _ = child.Handle;
        parent.Controls.Remove(child);

        parent.Dispose();

        Assert.False(child.IsDisposed);
        Assert.Null(child.Parent);
        Assert.True(child.IsHandleCreated);
        Assert.True(PInvoke.IsWindow((HWND)child.Handle));
        Assert.Same(child, Control.FromHandle(child.Handle));
    }

    // Scenario: disposing a hierarchy releases cached native fonts even while the disposed controls
    // remain referenced, without disposing the caller's font.
    [WinFormsTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Control_Dispose_Hierarchy_ReleasesCachedFonts(bool scaled, bool createHandles)
    {
        const int ChildCount = 24;
        const uint ResourceTolerance = 4;
        using Font font = new(FontFamily.GenericSansSerif, 12, FontStyle.Bold);
        using Process process = Process.GetCurrentProcess();
        HANDLE processHandle = (HANDLE)process.Handle;
        using Control warmParent = new() { Font = font };
        List<Control> warmControls = Populate(warmParent);
        warmParent.Dispose();
        Assert.NotEqual(0, GdiFlush());

        // Other tests may leave finalizable GDI objects in this process.
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        GC.WaitForPendingFinalizers();

        uint baseline = PInvokeCore.GetGuiResources(processHandle, GET_GUI_RESOURCES_FLAGS.GR_GDIOBJECTS);
        Assert.NotEqual(0u, baseline);

        using Control parent = new() { Font = font };
        List<Control> controls = Populate(parent);
        uint allocated = PInvokeCore.GetGuiResources(processHandle, GET_GUI_RESOURCES_FLAGS.GR_GDIOBJECTS);
        Assert.True(allocated >= baseline + ChildCount, $"Baseline: {baseline}; allocated: {allocated}");

        parent.Dispose();

        Assert.NotEqual(0, GdiFlush());
        uint after = PInvokeCore.GetGuiResources(processHandle, GET_GUI_RESOURCES_FLAGS.GR_GDIOBJECTS);
        Assert.NotEqual(0u, after);
        Assert.True(after <= baseline + ResourceTolerance, $"Baseline: {baseline}; after disposal: {after}");
        Assert.True(font.GetHeight() > 0);
        GC.KeepAlive(warmControls);
        GC.KeepAlive(controls);

        List<Control> Populate(Control root)
        {
            List<Control> result = [root];
            for (int i = 0; i < ChildCount; i++)
            {
                Control child = new() { Parent = root, Font = font };
                result.Add(child);
            }

            if (scaled)
            {
                foreach (Control control in result)
                {
                    control.ScaledControlFont = font;
                }
            }

            if (createHandles)
            {
                _ = root.Handle;
            }

            foreach (Control control in result)
            {
                _ = control.FontHandle;
            }

            return result;
        }
    }

    // Scenario: disposing a hierarchy releases custom background brushes but not the system brush,
    // caller-owned font or caller-owned image, whether or not windows were created.
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Control_Dispose_Hierarchy_ReleasesOwnedResourcesAndPreservesBorrowedResources(bool createHandles)
    {
        using Font font = new(FontFamily.GenericSansSerif, 12, FontStyle.Bold);
        using Bitmap image = new(2, 2);
        using Control parent = new() { BackColor = Color.Red, Font = font, BackgroundImage = image };
        using Control child = new() { Parent = parent, BackColor = Color.Blue };
        using Control systemColorChild = new() { Parent = parent, BackColor = SystemColors.Control };

        Assert.False(parent.IsHandleCreated);
        Assert.False(child.IsHandleCreated);
        Assert.False(systemColorChild.IsHandleCreated);
        if (createHandles)
        {
            _ = parent.Handle;
            _ = child.Handle;
            _ = systemColorChild.Handle;
            Assert.True(parent.IsHandleCreated);
            Assert.True(child.IsHandleCreated);
            Assert.True(systemColorChild.IsHandleCreated);
        }

        HBRUSH parentBrush = parent.BackColorBrush;
        HBRUSH childBrush = child.BackColorBrush;
        HBRUSH systemBrush = systemColorChild.BackColorBrush;
        Assert.Equal(OBJ_TYPE.OBJ_BRUSH, (OBJ_TYPE)PInvokeCore.GetObjectType(parentBrush));
        Assert.Equal(OBJ_TYPE.OBJ_BRUSH, (OBJ_TYPE)PInvokeCore.GetObjectType(childBrush));
        Assert.Equal(OBJ_TYPE.OBJ_BRUSH, (OBJ_TYPE)PInvokeCore.GetObjectType(systemBrush));

        parent.Dispose();

        // DeleteObject can be batched, so flush this thread before checking native handles.
        Assert.NotEqual(0, GdiFlush());
        Assert.Equal(0u, PInvokeCore.GetObjectType(parentBrush));
        Assert.Equal(0u, PInvokeCore.GetObjectType(childBrush));
        Assert.Equal(OBJ_TYPE.OBJ_BRUSH, (OBJ_TYPE)PInvokeCore.GetObjectType(systemBrush));
        Assert.True(font.GetHeight() > 0);
        image.SetPixel(0, 0, Color.Green);
        Assert.Equal(Color.Green.ToArgb(), image.GetPixel(0, 0).ToArgb());

        parent.Dispose();
        Assert.Equal(OBJ_TYPE.OBJ_BRUSH, (OBJ_TYPE)PInvokeCore.GetObjectType(systemBrush));
        Assert.True(font.GetHeight() > 0);
        Assert.Equal(Color.Green.ToArgb(), image.GetPixel(0, 0).ToArgb());
    }
}
