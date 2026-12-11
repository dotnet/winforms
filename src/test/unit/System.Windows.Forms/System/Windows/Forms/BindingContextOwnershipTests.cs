// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests sharing binding managers through inherited control binding contexts.
/// </summary>
public class BindingContextOwnershipTests
{
    [WinFormsFact]
    public void BindingContext_ChildOverrideAndReset_SharesInheritedManager()
    {
        // Siblings share the container's manager unless a child installs its own context.
        using ContainerControl container = new();
        using Control first = new();
        using Control second = new();
        container.Controls.Add(first);
        container.Controls.Add(second);
        List<int> source = [1];

        var inheritedContext = Assert.IsType<BindingContext>(container.BindingContext);
        Assert.Same(inheritedContext, first.BindingContext);
        Assert.Same(inheritedContext, second.BindingContext);
        var inheritedManager = Assert.IsType<CurrencyManager>(inheritedContext[source]);
        Assert.Same(inheritedManager, first.BindingContext![source]);
        Assert.Same(inheritedManager, second.BindingContext![source]);

        BindingContext localContext = [];
        first.BindingContext = localContext;
        Assert.Same(localContext, first.BindingContext);
        var localManager = Assert.IsType<CurrencyManager>(first.BindingContext![source]);
        Assert.NotSame(inheritedManager, localManager);
        Assert.Same(source, localManager.List);
        Assert.Same(inheritedManager, second.BindingContext![source]);

        first.BindingContext = null;
        Assert.Same(inheritedContext, first.BindingContext);
        Assert.Same(inheritedManager, first.BindingContext![source]);
        Assert.False(container.IsHandleCreated);
        Assert.False(first.IsHandleCreated);
        Assert.False(second.IsHandleCreated);
    }
}
