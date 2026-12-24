// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;
using Windows.Win32.System.SystemServices;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Verifies where a <see cref="Control"/> observes handled mouse event arguments.
/// </summary>
public class ControlMouseWheelRoutingTests
{
    private const uint WmMouseHorizontalWheel = 0x020E;

    [WinFormsTheory]
    [InlineData(120, false, false)]
    [InlineData(-120, true, false)]
    [InlineData(short.MinValue, true, true)]
    public void WndProc_MouseWheel_RoutesByFinalHandledState(int delta, bool markHandled, bool clearHandled)
    {
        // Wheel handlers share one payload, and only the final handled state determines default processing.
        using WheelRoutingControl control = new() { Visible = false, Location = new(100, 150) };
        HWND handle = (HWND)control.Handle;
        Point screenPoint = new(-20, -30);
        Point clientOrigin = control.PointToScreen(Point.Empty);
        Point expectedLocation = new(screenPoint.X - clientOrigin.X, screenPoint.Y - clientOrigin.Y);
        Message message = Message.Create(
            handle,
            PInvokeCore.WM_MOUSEWHEEL,
            WPARAM.MAKEWPARAM((int)MODIFIERKEYS_FLAGS.MK_LBUTTON, delta),
            PARAM.FromPoint(screenPoint));
        Message expectedDefaultMessage = message;
        message.Result = -1;
        HandledMouseEventArgs? firstArgs = null;
        int secondCalls = 0;

        control.MouseWheel += (sender, e) =>
        {
            Assert.Same(control, sender);
            Assert.Empty(control.DefaultMessages);
            Assert.Null(firstArgs);
            HandledMouseEventArgs args = Assert.IsType<HandledMouseEventArgs>(e);
            Assert.False(args.Handled);
            Assert.Equal(MouseButtons.None, args.Button);
            Assert.Equal(0, args.Clicks);
            Assert.Equal(expectedLocation.X, args.X);
            Assert.Equal(expectedLocation.Y, args.Y);
            Assert.Equal(expectedLocation, args.Location);
            Assert.Equal(delta, args.Delta);
            firstArgs = args;

            if (markHandled)
            {
                args.Handled = true;
            }
        };

        control.MouseWheel += (sender, e) =>
        {
            secondCalls++;
            Assert.Same(control, sender);
            Assert.Empty(control.DefaultMessages);
            HandledMouseEventArgs args = Assert.IsType<HandledMouseEventArgs>(e);
            Assert.Same(firstArgs, args);
            Assert.Equal(markHandled, args.Handled);

            if (clearHandled)
            {
                args.Handled = false;
            }
        };

        control.Dispatch(ref message);

        Assert.Equal(1, secondCalls);
        if (markHandled && !clearHandled)
        {
            Assert.Empty(control.DefaultMessages);
            Assert.Equal((nint)1, message.Result);
        }
        else
        {
            Assert.Equal(expectedDefaultMessage, Assert.Single(control.DefaultMessages));
            Assert.Equal(WheelRoutingControl.DefaultResult, message.Result);
        }
    }

    [WinFormsFact]
    public void WndProc_MouseHorizontalWheel_UsesDefaultProcessingWithoutRaisingMouseWheel()
    {
        // The horizontal message goes to the default procedure, not to managed vertical wheel handlers.
        using WheelRoutingControl control = new() { Visible = false };
        Message message = Message.Create(
            (HWND)control.Handle,
            WmMouseHorizontalWheel,
            WPARAM.MAKEWPARAM(0, 120),
            PARAM.FromPoint(new Point(-20, -30)));
        Message originalMessage = message;
        int calls = 0;
        control.MouseWheel += (_, _) => calls++;

        control.Dispatch(ref message);

        Assert.Equal(0, calls);
        Assert.Equal(originalMessage, Assert.Single(control.DefaultMessages));
        Assert.Equal(WheelRoutingControl.DefaultResult, message.Result);
    }

    [WinFormsTheory]
    [InlineData(null)]
    [InlineData(false)]
    [InlineData(true)]
    public void OnMouseMove_DoesNotUseHandledToCancelSubscribers(bool? initialHandled)
    {
        // A normal mouse event notifies every subscriber even if its payload starts or becomes handled.
        using WheelRoutingControl control = new();
        MouseEventArgs args = initialHandled is bool handled
            ? new HandledMouseEventArgs(MouseButtons.None, 0, 2, 3, 0, defaultHandledValue: handled)
            : new MouseEventArgs(MouseButtons.None, 0, 2, 3, 0);
        List<MouseEventArgs> received = [];
        control.MouseMove += (_, e) =>
        {
            received.Add(e);
            if (initialHandled is bool expectedHandled)
            {
                HandledMouseEventArgs handledArgs = Assert.IsType<HandledMouseEventArgs>(e);
                Assert.Equal(expectedHandled, handledArgs.Handled);
                handledArgs.Handled = true;
            }
        };
        control.MouseMove += (_, e) =>
        {
            received.Add(e);
            if (initialHandled.HasValue)
            {
                Assert.True(Assert.IsType<HandledMouseEventArgs>(e).Handled);
            }
        };

        control.RaiseMouseMove(args);

        Assert.Equal(2, received.Count);
        Assert.All(received, e => Assert.Same(args, e));
        Assert.False(control.IsHandleCreated);
    }

    /// <summary>
    ///  Lets tests dispatch messages and observe the default procedure without invoking native wheel handling.
    /// </summary>
    private sealed class WheelRoutingControl : Control
    {
        public const nint DefaultResult = 42;

        public List<Message> DefaultMessages { get; } = [];

        public void Dispatch(ref Message message) => WndProc(ref message);

        public void RaiseMouseMove(MouseEventArgs args) => OnMouseMove(args);

        /// <inheritdoc/>
        protected override void DefWndProc(ref Message m)
        {
            if (m.MsgInternal == PInvokeCore.WM_MOUSEWHEEL || m.MsgInternal == WmMouseHorizontalWheel)
            {
                DefaultMessages.Add(m);
                m.Result = DefaultResult;
                return;
            }

            base.DefWndProc(ref m);
        }
    }
}
