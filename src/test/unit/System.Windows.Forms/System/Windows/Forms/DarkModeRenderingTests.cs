// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;
using Microsoft.DotNet.RemoteExecutor;

namespace System.Windows.Forms.Tests;

public class DarkModeRenderingTests
{
    private static DarkMessageBoxScope? Pending => typeof(DarkMessageBoxScope).TestAccessor.Dynamic.s_pending;

    [WinFormsFact]
    public void DarkMessageBoxScope_NestedDisposedBeforeActivation_RestoresPreviousAndRemovesHook()
    {
        using DarkMessageBoxScope outer = new();
        DarkMessageBoxScope inner = new();
        Assert.Same(inner, Pending);

        inner.Dispose();

        Assert.Same(outer, Pending);
        Assert.True(((HHOOK)inner.TestAccessor.Dynamic._hook).IsNull);
    }

    [WinFormsFact]
    public void DarkMessageBoxScope_Consecutive_LeavesNothingPending()
    {
        for (int i = 0; i < 3; i++)
        {
            DarkMessageBoxScope scope = new();
            scope.Dispose();

            Assert.Null(Pending);
            Assert.True(((HHOOK)scope.TestAccessor.Dynamic._hook).IsNull);
        }
    }

    [WinFormsFact]
    public void DarkMode_Fixed3DControls_PrintDarkBorder()
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(static () =>
        {
            Application.SetColorMode(SystemColorMode.Dark);
            if (!Application.IsDarkModeEnabled)
            {
                return;
            }

            foreach (Control control in new Control[] { new ListBox(), new TreeView(), new ListView() })
            {
                using (control)
                {
                    control.Size = new Size(100, 100);
                    control.CreateControl();
                    using Bitmap bitmap = new(100, 100);
                    control.DrawToBitmap(bitmap, new Rectangle(0, 0, 100, 100));

                    Assert.Equal((control.GetType().Name, Color.FromArgb(67, 67, 67).ToArgb()), (control.GetType().Name, bitmap.GetPixel(0, control.Height / 2).ToArgb()));
                }
            }
        });

        Assert.Equal(RemoteExecutor.SuccessExitCode, handle.ExitCode);
    }

    [WinFormsFact]
    public void UpDownBase_EditBox_KeepsPreviousDarkTheme()
    {
        using NumericUpDown control = new();
        TextBox edit = control.Controls.OfType<TextBox>().Single();

        Assert.False((bool)edit.TestAccessor.Dynamic.SupportsModernDarkTheme);
    }
}
