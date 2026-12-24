// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests the translation and handling of native help messages.
/// </summary>
public class ControlHelpMessageTests
{
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void WndProc_Help_HandledControlsDefaultProcessing(bool handled)
    {
        // A control can consume the help request by setting Handled in its override.
        using HelpControl control = new() { HandleInOverride = handled };
        Point mousePosition = new(-123, 456);

        IntPtr result = control.DispatchHelpMessage(mousePosition);

        HelpEventArgs args = Assert.IsType<HelpEventArgs>(control.ReceivedArgs);
        Assert.Equal(mousePosition, args.MousePos);
        Assert.Equal(handled, args.Handled);
        Assert.Equal(handled ? 0 : 1, control.DefaultProcessingCount);
        Assert.Equal(handled ? IntPtr.Zero : HelpControl.s_defaultResult, result);
        Assert.False(control.IsHandleCreated);
    }

    [WinFormsFact]
    public void WndProc_Help_RaisesHelpRequestedWithControlAndMessageArguments()
    {
        // A subscribed handler receives the originating control and the same arguments created for the message.
        using HelpControl control = new();
        Point mousePosition = new(321, -654);
        int callCount = 0;
        HelpEventHandler handler = (sender, args) =>
        {
            callCount++;
            Assert.Same(control, sender);
            Assert.Same(control.ReceivedArgs, args);
            Assert.Equal(mousePosition, args.MousePos);
            Assert.False(args.Handled);
        };
        control.HelpRequested += handler;

        IntPtr result = control.DispatchHelpMessage(mousePosition);

        Assert.Equal(1, callCount);
        Assert.True(Assert.IsType<HelpEventArgs>(control.ReceivedArgs).Handled);
        Assert.Equal(0, control.DefaultProcessingCount);
        Assert.Equal(IntPtr.Zero, result);
        Assert.False(control.IsHandleCreated);
    }

    /// <summary>
    ///  Dispatches a help message and observes fallback without calling the native default procedure.
    /// </summary>
    private sealed class HelpControl : Control
    {
        internal static readonly IntPtr s_defaultResult = 1;

        internal bool HandleInOverride { get; init; }

        internal HelpEventArgs? ReceivedArgs { get; private set; }

        internal int DefaultProcessingCount { get; private set; }

        internal unsafe IntPtr DispatchHelpMessage(Point mousePosition)
        {
            HELPINFO info = new()
            {
                cbSize = (uint)sizeof(HELPINFO),
                MousePos = mousePosition
            };
            Message message = Message.Create(IntPtr.Zero, (int)PInvokeCore.WM_HELP, IntPtr.Zero, (nint)(&info));
            WndProc(ref message);

            return message.Result;
        }

        /// <inheritdoc/>
        protected override void OnHelpRequested(HelpEventArgs hevent)
        {
            ReceivedArgs = hevent;
            if (HandleInOverride)
            {
                hevent.Handled = true;
            }

            base.OnHelpRequested(hevent);
        }

        /// <inheritdoc/>
        protected override void DefWndProc(ref Message m)
        {
            if (m.Msg == (int)PInvokeCore.WM_HELP)
            {
                DefaultProcessingCount++;
                m.Result = s_defaultResult;
                return;
            }

            base.DefWndProc(ref m);
        }
    }
}
