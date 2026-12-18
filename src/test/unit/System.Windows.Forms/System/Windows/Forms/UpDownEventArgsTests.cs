// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

namespace System.Windows.Forms.Tests;

// NB: doesn't require thread affinity
public class UpDownEventArgsTests
{
    // The constructor stores any supplied button value as-is, including values outside the
    // up/down identifiers, without validating or normalizing it.
    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(int.MinValue)]
    [InlineData(int.MaxValue)]
    public void Ctor_Int(int buttonPushed)
    {
        UpDownEventArgs e = new(buttonPushed);
        Assert.Equal(buttonPushed, e.ButtonID);
    }

    // Invoking a multicast handler passes the same sender and argument instances to every
    // subscriber in subscription order, including a null sender.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void UpDownEventHandler_Invoke_PassesSameSenderAndArgsToEachHandler(bool nullSender)
    {
        object sender = nullSender ? null : new object();
        UpDownEventArgs args = new(2);
        List<(string Name, object Sender, UpDownEventArgs Args)> calls = [];

        UpDownEventHandler handler = (s, e) => calls.Add(("first", s, e));
        handler += (s, e) => calls.Add(("second", s, e));

        handler(sender, args);

        Assert.Equal(2, calls.Count);
        Assert.Equal("first", calls[0].Name);
        Assert.Equal("second", calls[1].Name);
        Assert.All(calls, call =>
        {
            Assert.Same(sender, call.Sender);
            Assert.Same(args, call.Args);
            Assert.Equal(2, call.Args.ButtonID);
        });
    }
}
