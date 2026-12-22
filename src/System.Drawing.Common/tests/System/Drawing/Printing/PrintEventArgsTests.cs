// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;

namespace System.Drawing.Printing.Tests;

public class PrintEventArgsTests
{
    // A default-constructed instance reports the zero-valued print action (print to file) and is not canceled.
    [Fact]
    public void Ctor_Default()
    {
        PrintEventArgs e = new();

        Assert.IsAssignableFrom<CancelEventArgs>(e);
        Assert.Equal(PrintAction.PrintToFile, e.PrintAction);
        Assert.False(e.Cancel);
    }

    // The action passed by the print pipeline is exposed unchanged and cancellation starts cleared.
    [Theory]
    [InlineData(PrintAction.PrintToFile)]
    [InlineData(PrintAction.PrintToPreview)]
    [InlineData(PrintAction.PrintToPrinter)]
    public void Ctor_PrintAction(PrintAction action)
    {
        PrintEventArgs e = new(action);

        Assert.Equal(action, e.PrintAction);
        Assert.False(e.Cancel);
    }

    // The inherited Cancel flag is shared with the CancelEventArgs base, so a value set through either
    // reference is observed through the other, and changing it does not affect the print action.
    [Theory]
    [InlineData(PrintAction.PrintToFile)]
    [InlineData(PrintAction.PrintToPreview)]
    [InlineData(PrintAction.PrintToPrinter)]
    public void Cancel_Set_GetReturnsExpected(PrintAction action)
    {
        PrintEventArgs e = new(action);
        CancelEventArgs baseArgs = e;

        e.Cancel = true;
        Assert.True(baseArgs.Cancel);
        Assert.Equal(action, e.PrintAction);

        baseArgs.Cancel = false;
        Assert.False(e.Cancel);
        Assert.Equal(action, e.PrintAction);

        baseArgs.Cancel = true;
        Assert.True(e.Cancel);

        e.Cancel = false;
        Assert.False(baseArgs.Cancel);
        Assert.Equal(action, e.PrintAction);
    }

    // A PrintEventHandler receives the exact sender and event data, and a handler's cancellation is visible to the raiser.
    [Fact]
    public void PrintEventHandler_Invoke_PassesSenderAndArgs()
    {
        object sender = new();
        PrintEventArgs args = new(PrintAction.PrintToPreview);
        int callCount = 0;

        PrintEventHandler handler = (object s, PrintEventArgs e) =>
        {
            Assert.Same(sender, s);
            Assert.Same(args, e);
            e.Cancel = true;
            callCount++;
        };

        handler(sender, args);

        Assert.Equal(1, callCount);
        Assert.True(args.Cancel);
        Assert.Equal(PrintAction.PrintToPreview, args.PrintAction);
    }
}
