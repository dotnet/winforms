// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.Drawing;

namespace System.Windows.Forms.Tests;

// NB: doesn't require thread affinity
public class HandledMouseEventArgsTests
{
    [Theory]
    [InlineData(MouseButtons.Left, 1, 2, 3, 4)]
    [InlineData((MouseButtons)1, 0, 0, 0, 0)]
    [InlineData((MouseButtons)3, -1, -1, -1, -2)]
    [InlineData(MouseButtons.Left | MouseButtons.XButton2, int.MaxValue, int.MinValue, int.MaxValue, int.MinValue)]
    [InlineData(MouseButtons.Right | MouseButtons.XButton1, int.MinValue, int.MaxValue, int.MinValue, int.MaxValue)]
    public void Ctor_MouseButtons_Int_Int_Int_Int(MouseButtons button, int clicks, int x, int y, int delta)
    {
        // The default remains unhandled even with combined buttons and extreme payload values.
        HandledMouseEventArgs e = new(button, clicks, x, y, delta);
        Assert.Equal(button, e.Button);
        Assert.Equal(clicks, e.Clicks);
        Assert.Equal(x, e.X);
        Assert.Equal(y, e.Y);
        Assert.Equal(delta, e.Delta);
        Assert.Equal(new Point(x, y), e.Location);
        Assert.False(e.Handled);
    }

    [Theory]
    [InlineData(MouseButtons.Left, 1, 2, 3, 4, true)]
    [InlineData((MouseButtons)1, 0, 0, 0, 0, true)]
    [InlineData((MouseButtons)3, -1, -1, -1, -2, false)]
    [InlineData(MouseButtons.Left | MouseButtons.XButton2, int.MaxValue, int.MinValue, int.MaxValue, int.MinValue, true)]
    [InlineData(MouseButtons.Right | MouseButtons.XButton1, int.MinValue, int.MaxValue, int.MinValue, int.MaxValue, false)]
    public void Ctor_MouseButtons_Int_Int_Int_Int_Bool(MouseButtons button, int clicks, int x, int y, int delta, bool handled)
    {
        // The explicit handled state is stored independently of the mouse payload.
        HandledMouseEventArgs e = new(button, clicks, x, y, delta, handled);
        Assert.Equal(button, e.Button);
        Assert.Equal(clicks, e.Clicks);
        Assert.Equal(x, e.X);
        Assert.Equal(y, e.Y);
        Assert.Equal(delta, e.Delta);
        Assert.Equal(new Point(x, y), e.Location);
        Assert.Equal(handled, e.Handled);
    }
}
