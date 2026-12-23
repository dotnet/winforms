// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests how <see cref="Control.DataContext"/> is inherited through a control hierarchy and when
///  <see cref="Control.DataContextChanged"/> is raised.
/// </summary>
public class ControlDataContextTests
{
    // Scenario: a control without its own data context reports its nearest ancestor's value, including
    // after it is removed from or moved to another parent.
    [WinFormsFact]
    public void Control_DataContext_Unset_InheritsFromAncestorsAndFollowsReparenting()
    {
        DataContextValue firstContext = new("first");
        DataContextValue secondContext = new("second");
        using Control firstParent = new() { DataContext = firstContext };
        using Control secondParent = new() { DataContext = secondContext };
        using Control child = new() { Parent = firstParent };
        using Control grandchild = new() { Parent = child };

        Assert.Same(firstContext, child.DataContext);
        Assert.Same(firstContext, grandchild.DataContext);
        Assert.False(HasLocalDataContext(child));
        Assert.False(HasLocalDataContext(grandchild));

        firstParent.Controls.Remove(child);
        Assert.Null(child.DataContext);
        Assert.Null(grandchild.DataContext);

        secondParent.Controls.Add(child);
        Assert.Same(secondContext, child.DataContext);
        Assert.Same(secondContext, grandchild.DataContext);
        Assert.False(HasLocalDataContext(child));
    }

    // Scenario: changing an ancestor's data context raises DataContextChanged exactly once on the ancestor
    // and on every descendant that inherits the value.
    [WinFormsFact]
    public void Control_DataContext_SetOnAncestor_RaisesChangedOnInheritingDescendants()
    {
        DataContextValue context = new("context");
        using Control parent = new();
        using Control child = new() { Parent = parent };
        using Control grandchild = new() { Parent = child };
        DataContextChangedCounter parentCounter = new(parent);
        DataContextChangedCounter childCounter = new(child);
        DataContextChangedCounter grandchildCounter = new(grandchild);

        parent.DataContext = context;

        Assert.Same(context, grandchild.DataContext);
        Assert.Equal(1, parentCounter.Count);
        Assert.Equal(1, childCounter.Count);
        Assert.Equal(1, grandchildCounter.Count);
    }

    // Scenario: explicitly assigning null to a child masks its parent's non-null data context for the
    // child and its descendants. Assigning null again, or changing the parent to another non-null value,
    // raises no further change. The mask is dropped silently once the parent's value becomes null too,
    // after which the child tracks the parent again.
    [WinFormsFact]
    public void Control_DataContext_ExplicitNull_MasksParentContextUntilParentMatches()
    {
        DataContextValue parentContext = new("parent");
        DataContextValue otherContext = new("other");
        DataContextValue nextContext = new("next");
        using Control parent = new() { DataContext = parentContext };
        using Control child = new() { Parent = parent };
        using Control grandchild = new() { Parent = child };
        DataContextChangedCounter childCounter = new(child);
        DataContextChangedCounter grandchildCounter = new(grandchild);

        child.DataContext = null;

        Assert.Same(parentContext, parent.DataContext);
        Assert.Null(child.DataContext);
        Assert.Null(grandchild.DataContext);
        Assert.True(HasLocalDataContext(child));
        Assert.Equal(1, childCounter.Count);
        Assert.Equal(1, grandchildCounter.Count);

        child.DataContext = null;

        Assert.Null(child.DataContext);
        Assert.True(HasLocalDataContext(child));
        Assert.Equal(1, childCounter.Count);
        Assert.Equal(1, grandchildCounter.Count);

        parent.DataContext = otherContext;

        Assert.Null(child.DataContext);
        Assert.Null(grandchild.DataContext);
        Assert.True(HasLocalDataContext(child));
        Assert.Equal(1, childCounter.Count);
        Assert.Equal(1, grandchildCounter.Count);

        parent.DataContext = null;

        Assert.Null(child.DataContext);
        Assert.False(HasLocalDataContext(child));
        Assert.Equal(1, childCounter.Count);
        Assert.Equal(1, grandchildCounter.Count);

        parent.DataContext = nextContext;

        Assert.Same(nextContext, child.DataContext);
        Assert.Same(nextContext, grandchild.DataContext);
        Assert.Equal(2, childCounter.Count);
        Assert.Equal(2, grandchildCounter.Count);
    }

    // Scenario: assigning a child the value its parent already has (the same instance or an equal one)
    // removes the child's local override, raises DataContextChanged once, and makes the child follow
    // later parent changes.
    [WinFormsTheory]
    [BoolData]
    public void Control_DataContext_SetParentValue_RemovesLocalOverride(bool useEqualInstance)
    {
        DataContextValue parentContext = new("parent");
        DataContextValue nextContext = new("next");
        using Control parent = new() { DataContext = parentContext };
        using Control child = new() { Parent = parent, DataContext = new DataContextValue("local") };
        using Control grandchild = new() { Parent = child };
        DataContextChangedCounter childCounter = new(child);
        DataContextChangedCounter grandchildCounter = new(grandchild);
        Assert.True(HasLocalDataContext(child));

        child.DataContext = useEqualInstance ? new DataContextValue("parent") : parentContext;

        Assert.Same(parentContext, child.DataContext);
        Assert.Same(parentContext, grandchild.DataContext);
        Assert.False(HasLocalDataContext(child));
        Assert.Equal(1, childCounter.Count);
        Assert.Equal(1, grandchildCounter.Count);

        parent.DataContext = nextContext;

        Assert.Same(nextContext, child.DataContext);
        Assert.Same(nextContext, grandchild.DataContext);
        Assert.Equal(2, childCounter.Count);
        Assert.Equal(2, grandchildCounter.Count);
    }

    // Scenario: assigning a child a value equal to the context it already inherits neither raises
    // DataContextChanged nor creates a local override, so the child keeps following its parent.
    [WinFormsTheory]
    [BoolData]
    public void Control_DataContext_SetValueEqualToInherited_DoesNotRaiseChangedOrStoreOverride(bool useEqualInstance)
    {
        DataContextValue parentContext = new("parent");
        DataContextValue nextContext = new("next");
        using Control parent = new() { DataContext = parentContext };
        using Control child = new() { Parent = parent };
        DataContextChangedCounter childCounter = new(child);

        child.DataContext = useEqualInstance ? new DataContextValue("parent") : parentContext;

        Assert.Same(parentContext, child.DataContext);
        Assert.False(HasLocalDataContext(child));
        Assert.Equal(0, childCounter.Count);

        parent.DataContext = nextContext;

        Assert.Same(nextContext, child.DataContext);
        Assert.Equal(1, childCounter.Count);
    }

    // Scenario: reassigning a value equal to a child's existing local override does not raise
    // DataContextChanged and keeps the originally stored instance and override.
    [WinFormsTheory]
    [BoolData]
    public void Control_DataContext_SetValueEqualToLocalOverride_DoesNotRaiseChanged(bool useEqualInstance)
    {
        DataContextValue localContext = new("local");
        using Control parent = new() { DataContext = new DataContextValue("parent") };
        using Control child = new() { Parent = parent, DataContext = localContext };
        using Control grandchild = new() { Parent = child };
        DataContextChangedCounter childCounter = new(child);
        DataContextChangedCounter grandchildCounter = new(grandchild);

        child.DataContext = useEqualInstance ? new DataContextValue("local") : localContext;

        Assert.Same(localContext, child.DataContext);
        Assert.True(HasLocalDataContext(child));
        Assert.Equal(0, childCounter.Count);
        Assert.Equal(0, grandchildCounter.Count);
    }

    // Scenario: assigning null to a parentless control that has no data context is a no-op, and clearing
    // a parentless control's value back to null removes its stored value.
    [WinFormsFact]
    public void Control_DataContext_SetNullOnRoot_ClearsStoredValueWithoutSpuriousChange()
    {
        using Control control = new();
        DataContextChangedCounter counter = new(control);

        control.DataContext = null;

        Assert.Null(control.DataContext);
        Assert.False(HasLocalDataContext(control));
        Assert.Equal(0, counter.Count);

        control.DataContext = new DataContextValue("context");
        Assert.True(HasLocalDataContext(control));
        Assert.Equal(1, counter.Count);

        control.DataContext = null;

        Assert.Null(control.DataContext);
        Assert.False(HasLocalDataContext(control));
        Assert.Equal(2, counter.Count);
    }

    // Scenario: when a non-null parent context changes to a value equal to a child's local override, the
    // override is dropped without raising DataContextChanged on the child or its descendants, and the
    // child follows later parent changes.
    [WinFormsFact]
    public void Control_DataContext_ParentChangesToChildOverride_RemovesOverrideWithoutRaisingChanged()
    {
        DataContextValue childContext = new("shared");
        DataContextValue nextContext = new("next");
        using Control parent = new() { DataContext = new DataContextValue("parent") };
        using Control child = new() { Parent = parent, DataContext = childContext };
        using Control grandchild = new() { Parent = child };
        DataContextChangedCounter childCounter = new(child);
        DataContextChangedCounter grandchildCounter = new(grandchild);

        DataContextValue parentContext = new("shared");
        parent.DataContext = parentContext;

        Assert.Same(parentContext, child.DataContext);
        Assert.Same(parentContext, grandchild.DataContext);
        Assert.False(HasLocalDataContext(child));
        Assert.Equal(0, childCounter.Count);
        Assert.Equal(0, grandchildCounter.Count);

        parent.DataContext = nextContext;

        Assert.Same(nextContext, child.DataContext);
        Assert.Same(nextContext, grandchild.DataContext);
        Assert.Equal(1, childCounter.Count);
        Assert.Equal(1, grandchildCounter.Count);
    }

    // Scenario: while a child keeps a non-null local override, changing its parent's context to a different
    // value leaves the child's effective value unchanged, so neither the child nor its descendants raise
    // DataContextChanged.
    [WinFormsFact]
    public void Control_DataContext_ParentChangesWhileChildOverridden_DoesNotRaiseChangedOnSubtree()
    {
        DataContextValue childContext = new("child");
        using Control parent = new() { DataContext = new DataContextValue("parent") };
        using Control child = new() { Parent = parent, DataContext = childContext };
        using Control grandchild = new() { Parent = child };
        DataContextChangedCounter parentCounter = new(parent);
        DataContextChangedCounter childCounter = new(child);
        DataContextChangedCounter grandchildCounter = new(grandchild);

        parent.DataContext = new DataContextValue("other");
        parent.DataContext = null;

        Assert.Same(childContext, child.DataContext);
        Assert.Same(childContext, grandchild.DataContext);
        Assert.True(HasLocalDataContext(child));
        Assert.Equal(2, parentCounter.Count);
        Assert.Equal(0, childCounter.Count);
        Assert.Equal(0, grandchildCounter.Count);
    }

    // Scenario: resetting DataContext through its property descriptor removes a child's local override so
    // the child inherits its parent's value again, and raises DataContextChanged on the child and its
    // descendants because their effective value changed.
    [WinFormsFact]
    public void Control_DataContext_ResetValue_RestoresInheritanceAndRaisesChanged()
    {
        DataContextValue parentContext = new("parent");
        using Control parent = new() { DataContext = parentContext };
        using Control child = new() { Parent = parent, DataContext = null };
        using Control grandchild = new() { Parent = child };
        DataContextChangedCounter childCounter = new(child);
        DataContextChangedCounter grandchildCounter = new(grandchild);
        PropertyDescriptor property = GetDataContextProperty(child);
        Assert.Null(child.DataContext);
        Assert.True(property.CanResetValue(child));

        property.ResetValue(child);

        Assert.Same(parentContext, child.DataContext);
        Assert.Same(parentContext, grandchild.DataContext);
        Assert.False(property.CanResetValue(child));
        Assert.False(property.ShouldSerializeValue(child));
        Assert.Equal(1, childCounter.Count);
        Assert.Equal(1, grandchildCounter.Count);
    }

    // Scenario: resetting a local override that already equals the inherited value (because the child was
    // moved under a parent with an equal context) removes the override without raising DataContextChanged.
    [WinFormsFact]
    public void Control_DataContext_ResetValueEqualToInherited_DoesNotRaiseChanged()
    {
        DataContextValue childContext = new("shared");
        using Control firstParent = new() { DataContext = new DataContextValue("first") };
        using Control secondParent = new() { DataContext = new DataContextValue("shared") };
        using Control child = new() { Parent = firstParent, DataContext = childContext };
        secondParent.Controls.Add(child);
        DataContextChangedCounter childCounter = new(child);
        PropertyDescriptor property = GetDataContextProperty(child);
        Assert.True(property.CanResetValue(child));

        property.ResetValue(child);

        Assert.Same(secondParent.DataContext, child.DataContext);
        Assert.False(property.ShouldSerializeValue(child));
        Assert.Equal(0, childCounter.Count);
    }

    // Scenario: a StrongBox<object> assigned as the data context is returned as-is rather than being
    // unwrapped, and changing the parent to the boxed content does not drop the child's override.
    [WinFormsFact]
    public void Control_DataContext_StrongBoxValue_IsReturnedWithoutUnwrapping()
    {
        DataContextValue boxedContext = new("boxed");
        StrongBox<object> box = new(boxedContext);
        using Control parent = new();
        using Control child = new() { Parent = parent, DataContext = box };
        DataContextChangedCounter childCounter = new(child);

        Assert.Same(box, child.DataContext);

        parent.DataContext = boxedContext;

        Assert.Same(box, child.DataContext);
        Assert.True(HasLocalDataContext(child));
        Assert.Equal(0, childCounter.Count);
    }

    private static PropertyDescriptor GetDataContextProperty(Control control)
        => TypeDescriptor.GetProperties(control)[nameof(Control.DataContext)]!;

    private static bool HasLocalDataContext(Control control)
        => GetDataContextProperty(control).ShouldSerializeValue(control);

    /// <summary>
    ///  A data context value with value equality, so tests can distinguish equal instances from the same instance.
    /// </summary>
    private sealed record DataContextValue(string Name);

    /// <summary>
    ///  Counts <see cref="Control.DataContextChanged"/> notifications and validates their sender and arguments.
    /// </summary>
    private sealed class DataContextChangedCounter
    {
        public DataContextChangedCounter(Control control)
        {
            control.DataContextChanged += (sender, e) =>
            {
                Assert.Same(control, sender);
                Assert.Same(EventArgs.Empty, e);
                Count++;
            };
        }

        public int Count { get; private set; }
    }
}
