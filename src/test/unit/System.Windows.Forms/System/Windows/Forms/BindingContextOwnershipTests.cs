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
        // Existing sibling bindings share a manager, and a child's override moves only its own binding.
        using ContainerControl container = new();
        using Control first = new();
        using Control second = new();
        container.Controls.Add(first);
        container.Controls.Add(second);
        List<string> source = ["item"];
        Binding firstBinding = first.DataBindings.Add(nameof(Control.Text), source, dataMember: null);
        Binding secondBinding = second.DataBindings.Add(nameof(Control.Text), source, dataMember: null);

        BindingContext inheritedContext = [];
        container.BindingContext = inheritedContext;
        Assert.Same(inheritedContext, first.BindingContext);
        Assert.Same(inheritedContext, second.BindingContext);
        var inheritedManager = Assert.IsType<CurrencyManager>(inheritedContext[source]);
        Assert.Same(inheritedManager, firstBinding.BindingManagerBase);
        Assert.Same(inheritedManager, secondBinding.BindingManagerBase);

        BindingContext localContext = [];
        first.BindingContext = localContext;
        Assert.Same(localContext, first.BindingContext);
        var localManager = Assert.IsType<CurrencyManager>(localContext[source]);
        Assert.NotSame(inheritedManager, localManager);
        Assert.Same(source, localManager.List);
        Assert.Same(localManager, firstBinding.BindingManagerBase);
        Assert.Same(inheritedManager, secondBinding.BindingManagerBase);
        Assert.Same(firstBinding, Assert.Single(localManager.Bindings));
        Assert.Same(secondBinding, Assert.Single(inheritedManager.Bindings));

        first.BindingContext = null;
        Assert.Same(inheritedContext, first.BindingContext);
        Assert.Same(inheritedManager, firstBinding.BindingManagerBase);
        Assert.Same(inheritedManager, secondBinding.BindingManagerBase);
        Assert.Empty(localManager.Bindings);
        Binding[] sharedBindings = [.. inheritedManager.Bindings.Cast<Binding>()];
        Assert.Equal(2, sharedBindings.Length);
        Assert.Contains(firstBinding, sharedBindings);
        Assert.Contains(secondBinding, sharedBindings);
        Assert.False(container.IsHandleCreated);
        Assert.False(first.IsHandleCreated);
        Assert.False(second.IsHandleCreated);
    }
}
