// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.InteropServices;
using Microsoft.DotNet.RemoteExecutor;

namespace System.Windows.Forms.Tests;

public class DarkTaskDialogScopeTests
{
    private const string Switch = "System.Windows.Forms.EnableDarkTaskDialog";

    private static List<(nint Slot, nint Original, nint Replacement)> Patches
        => (List<(nint, nint, nint)>)typeof(DarkTaskDialogScope).TestAccessor.Dynamic.s_patches;

    private static object? Themes => (object?)typeof(DarkTaskDialogScope).TestAccessor.Dynamic.s_themes;

    private static int HostsOf(Control control)
        => ((Collections.IEnumerable)typeof(DarkTaskDialogScope).TestAccessor.Dynamic.s_hosts)
            .Cast<NativeWindow>()
            .Count(host => host.Handle == control.Handle);

    private static void Enable()
    {
        AppContext.SetSwitch(Switch, true);
        Application.SetColorMode(SystemColorMode.Dark);
        NativeLibrary.Load("comctl32.dll", typeof(Control).Assembly, DllImportSearchPath.System32);
    }

    [WinFormsFact]
    public void DarkTaskDialogScope_SwitchOff_LeavesImportsUnchanged()
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(static () =>
        {
            Application.SetColorMode(SystemColorMode.Dark);
            using ThemingScope theming = new(useVisualStyles: true);

            Assert.Null(DarkTaskDialogScope.TryCreate());
            Assert.Empty(Patches);
        });

        Assert.Equal(RemoteExecutor.SuccessExitCode, handle.ExitCode);
    }

    [WinFormsFact]
    public void DarkTaskDialogScope_Nested_RestoresImportsOnlyAfterLastDispose()
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(static () =>
        {
            using ThemingScope theming = new(useVisualStyles: true);
            Enable();
            DarkTaskDialogScope? outer = DarkTaskDialogScope.TryCreate();
            if (outer is null)
            {
                return;
            }

            DarkTaskDialogScope? inner = DarkTaskDialogScope.TryCreate();
            Assert.NotNull(inner);
            var patches = Patches.ToArray();
            Assert.NotEmpty(patches);

            inner.Dispose();
            Assert.All(patches, patch => Assert.Equal(patch.Replacement, Marshal.ReadIntPtr(patch.Slot)));

            outer.Dispose();
            Assert.Empty(Patches);
            Assert.Null(Themes);
            Assert.All(patches, patch => Assert.Equal(patch.Original, Marshal.ReadIntPtr(patch.Slot)));
        });

        Assert.Equal(RemoteExecutor.SuccessExitCode, handle.ExitCode);
    }

    [WinFormsFact]
    public void DarkTaskDialogScope_TwoThreads_KeepsImportsUntilBothDispose()
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(static () =>
        {
            using ThemingScope theming = new(useVisualStyles: true);
            Enable();
            DarkTaskDialogScope? first = DarkTaskDialogScope.TryCreate();
            if (first is null)
            {
                return;
            }

            using ManualResetEventSlim created = new();
            using ManualResetEventSlim release = new();
            Thread other = new(() =>
            {
                using ThemingScope otherTheming = new(useVisualStyles: true);
                DarkTaskDialogScope? second = DarkTaskDialogScope.TryCreate();
                Assert.NotNull(second);
                created.Set();
                release.Wait();
                second.Dispose();
                Assert.Null(Themes);
            });
            other.SetApartmentState(ApartmentState.STA);
            other.Start();
            created.Wait();
            var patches = Patches.ToArray();

            first.Dispose();
            Assert.Null(Themes);
            Assert.All(patches, patch => Assert.Equal(patch.Replacement, Marshal.ReadIntPtr(patch.Slot)));

            release.Set();
            other.Join();
            Assert.Empty(Patches);
            Assert.All(patches, patch => Assert.Equal(patch.Original, Marshal.ReadIntPtr(patch.Slot)));
        });

        Assert.Equal(RemoteExecutor.SuccessExitCode, handle.ExitCode);
    }

    [WinFormsFact]
    public void DarkTaskDialogScope_ApplyToWindowAgain_HostsNewChildrenOnce()
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(static () =>
        {
            using ThemingScope theming = new(useVisualStyles: true);
            Enable();
            using DarkTaskDialogScope? scope = DarkTaskDialogScope.TryCreate();
            if (scope is null)
            {
                return;
            }

            using Form form = new();
            Panel first = new() { Parent = form };
            _ = form.Handle;
            _ = first.Handle;
            DarkTaskDialogScope.ApplyToWindow((HWND)form.Handle);
            Assert.Equal(1, HostsOf(first));

            Panel second = new() { Parent = form };
            _ = second.Handle;
            DarkTaskDialogScope.ApplyToWindow((HWND)form.Handle);

            Assert.Equal(1, HostsOf(first));
            Assert.Equal(1, HostsOf(second));
        });

        Assert.Equal(RemoteExecutor.SuccessExitCode, handle.ExitCode);
    }
}
