// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;

namespace System.Windows.Forms.Tests;

#if NET11_0_OR_GREATER
public class ControlMutationExtensionsTests
{
    [Fact]
    public void SuspendPainting_NullTarget_ReturnsNoOpScope()
    {
        // The painting-only overload treats a missing target as nothing to suspend, so the
        // returned scope can be disposed (even repeatedly) without throwing.
        IDisposable scope = ControlMutationExtensions.SuspendPainting(target: null!);

        Assert.NotNull(scope);
        scope.Dispose();
        scope.Dispose();
    }

    [Theory]
    [InlineData(LayoutSuspendTraversal.None)]
    [InlineData(LayoutSuspendTraversal.TargetOnly)]
    [InlineData(LayoutSuspendTraversal.TargetAndDescendants)]
    [InlineData((LayoutSuspendTraversal)(-1))]
    [InlineData((LayoutSuspendTraversal)3)]
    public void SuspendPainting_TraversalWithNullTarget_ThrowsArgumentNullException(
        LayoutSuspendTraversal layoutSuspendTraversal)
    {
        // Unlike the painting-only overload, the layout overload rejects a missing target, and it
        // does so before validating the traversal value.
        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(
            () => ControlMutationExtensions.SuspendPainting(null!, layoutSuspendTraversal));

        Assert.Equal("target", exception.ParamName);
    }

    [Fact]
    public void SuspendPainting_FilterWithNullTarget_ThrowsArgumentNullExceptionWithoutCallingFilter()
    {
        // The predicate overload rejects a missing target without ever invoking the predicate.
        int filterCallCount = 0;

        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(
            () => ControlMutationExtensions.SuspendPainting(null!, _ =>
            {
                filterCallCount++;
                return true;
            }));

        Assert.Equal("target", exception.ParamName);
        Assert.Equal(0, filterCallCount);
    }

    [Fact]
    public void SuspendPainting_NullFilterAndNullTarget_ThrowsArgumentNullExceptionForFilter()
    {
        // When both arguments are missing, the predicate is reported first.
        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(
            () => ControlMutationExtensions.SuspendPainting(null!, (Func<Control, bool>)null!));

        Assert.Equal("suspendLayoutContainerFilter", exception.ParamName);
    }

    [Fact]
    public void SuspendPainting_NullFilterAndNonControlTarget_ThrowsArgumentNullExceptionWithoutBeginning()
    {
        // A missing predicate is reported before the target type is checked, and painting is not suspended.
        RecordingSuspendPaintingTarget target = new();

        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(
            () => target.SuspendPainting((Func<Control, bool>)null!));

        Assert.Equal("suspendLayoutContainerFilter", exception.ParamName);
        Assert.Equal(0, target.BeginCallCount);
        Assert.Equal(0, target.EndCallCount);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    public void SuspendPainting_InvalidTraversalAndNonControlTarget_ThrowsInvalidOperationException(int value)
    {
        // A non-control target is rejected before the traversal value is validated.
        RecordingSuspendPaintingTarget target = new();

        Assert.Throws<InvalidOperationException>(
            () => target.SuspendPainting((LayoutSuspendTraversal)value));
        Assert.Equal(0, target.BeginCallCount);
        Assert.Equal(0, target.EndCallCount);
    }

    [WinFormsTheory]
    [InlineData(3)]
    [InlineData(int.MaxValue)]
    [InlineData(int.MinValue)]
    public void SuspendPainting_InvalidTraversal_ThrowsWithoutSuspendingPaintingOrLayout(int value)
    {
        // Undefined traversal values are rejected before any painting or layout suspension starts.
        using Control control = new();
        using Control child = new();
        control.Controls.Add(child);
        Assert.NotEqual(IntPtr.Zero, control.Handle);

        InvalidEnumArgumentException exception = Assert.Throws<InvalidEnumArgumentException>(
            () => control.SuspendPainting((LayoutSuspendTraversal)value));

        Assert.Equal("layoutSuspendTraversal", exception.ParamName);
        Assert.Equal(0, control.SuspendPaintingCount);
        Assert.False(control.IsUpdating());
        Assert.Equal((byte)0, control.LayoutSuspendCount);
        Assert.Equal((byte)0, child.LayoutSuspendCount);
    }

    [WinFormsFact]
    public void SuspendPainting_TargetAndDescendants_SuspendsEveryBranchOfTree()
    {
        // Every control in a branching tree, including siblings at each level, suspends layout once
        // and is resumed when the scope ends.
        using Control root = new();
        using Control first = new();
        using Control firstChild1 = new();
        using Control firstChild2 = new();
        using Control second = new();
        using Control secondChild = new();
        root.Controls.AddRange([first, second]);
        first.Controls.AddRange([firstChild1, firstChild2]);
        second.Controls.Add(secondChild);
        Control[] tree = [root, first, firstChild1, firstChild2, second, secondChild];

        IDisposable scope = root.SuspendPainting(LayoutSuspendTraversal.TargetAndDescendants);

        Assert.All(tree, control => Assert.Equal((byte)1, control.LayoutSuspendCount));
        Assert.All(tree, control => Assert.False(control.IsHandleCreated));

        scope.Dispose();

        Assert.All(tree, control => Assert.Equal((byte)0, control.LayoutSuspendCount));
    }

    [WinFormsFact]
    public void SuspendPainting_Filter_VisitsTreeDepthFirstInChildOrder()
    {
        // The predicate sees each control exactly once: the target first, then each child followed by
        // its own descendants, in collection order.
        using Control root = new();
        using Control first = new();
        using Control firstChild1 = new();
        using Control firstChild2 = new();
        using Control second = new();
        using Control secondChild = new();
        root.Controls.AddRange([first, second]);
        first.Controls.AddRange([firstChild1, firstChild2]);
        second.Controls.Add(secondChild);
        List<Control> visitedControls = [];

        using IDisposable scope = root.SuspendPainting(candidate =>
        {
            visitedControls.Add(candidate);
            return false;
        });

        Assert.Equal([root, first, firstChild1, firstChild2, second, secondChild], visitedControls);
    }

    [WinFormsFact]
    public void SuspendPainting_FilterExcludesTarget_SuspendsOnlySelectedDescendants()
    {
        // The predicate can leave the target's own layout running while suspending its descendants,
        // and painting is still suspended for the target.
        using Control root = new();
        using Control child = new();
        using Control grandchild = new();
        root.Controls.Add(child);
        child.Controls.Add(grandchild);
        Assert.NotEqual(IntPtr.Zero, root.Handle);

        IDisposable scope = root.SuspendPainting(candidate => candidate != root);

        Assert.Equal((byte)0, root.LayoutSuspendCount);
        Assert.Equal((byte)1, child.LayoutSuspendCount);
        Assert.Equal((byte)1, grandchild.LayoutSuspendCount);
        Assert.True(root.IsUpdating());

        scope.Dispose();

        Assert.Equal((byte)0, child.LayoutSuspendCount);
        Assert.Equal((byte)0, grandchild.LayoutSuspendCount);
        Assert.False(root.IsUpdating());
    }

    [WinFormsFact]
    public void SuspendPainting_FilterSelectsNothing_SuspendsPaintingButNotLayout()
    {
        // A predicate that rejects every control behaves like painting-only suspension: layout
        // still runs immediately while painting stays suspended until the scope ends.
        using Control root = new();
        using Control child = new();
        root.Controls.Add(child);
        Assert.NotEqual(IntPtr.Zero, root.Handle);
        int layoutCallCount = 0;
        root.Layout += (sender, e) => layoutCallCount++;

        IDisposable scope = root.SuspendPainting(static _ => false);
        root.PerformLayout();

        Assert.Equal(1, layoutCallCount);
        Assert.Equal((byte)0, root.LayoutSuspendCount);
        Assert.Equal((byte)0, child.LayoutSuspendCount);
        Assert.True(root.IsUpdating());

        scope.Dispose();

        Assert.Equal(1, layoutCallCount);
        Assert.False(root.IsUpdating());
    }

    [WinFormsFact]
    public void SuspendPainting_None_SuspendsPaintingButRunsLayoutImmediately()
    {
        // Choosing no layout traversal still suspends painting until the scope ends, while layout
        // requests made inside the scope run immediately.
        using Control root = new();
        root.CreateControl();
        List<string> events = [];
        root.Layout += (sender, e) => events.Add("layout");
        root.Invalidated += (sender, e) => events.Add("invalidated");

        IDisposable scope = root.SuspendPainting(LayoutSuspendTraversal.None);
        root.PerformLayout();

        Assert.Equal(["layout"], events);
        Assert.Equal(1, root.SuspendPaintingCount);
        Assert.True(root.IsUpdating());

        scope.Dispose();

        Assert.Equal(["layout", "invalidated"], events);
        Assert.Equal(0, root.SuspendPaintingCount);
        Assert.False(root.IsUpdating());
    }

    [WinFormsFact]
    public void SuspendPainting_TargetOnly_DefersOnlyTargetLayout()
    {
        // Only the target's layout is deferred; a child laid out during the scope runs immediately,
        // and the target's pending layout runs once when the scope ends.
        using Control root = new();
        using Control child = new();
        root.Controls.Add(child);
        root.CreateControl();
        child.CreateControl();
        List<string> events = [];
        root.Layout += (sender, e) => events.Add("root-layout");
        child.Layout += (sender, e) => events.Add("child-layout");

        IDisposable scope = root.SuspendPainting(LayoutSuspendTraversal.TargetOnly);
        root.PerformLayout();
        child.PerformLayout();

        Assert.Equal(["child-layout"], events);

        scope.Dispose();

        Assert.Equal(["child-layout", "root-layout"], events);
    }

    [WinFormsFact]
    public void SuspendPainting_TargetAndDescendants_UsesTreeCapturedAtStart()
    {
        // The set of suspended controls is captured when the scope starts: a child added later is not
        // suspended, and a child removed during the scope is still resumed when the scope ends.
        using Control root = new();
        using Control removedChild = new();
        using Control addedChild = new();
        root.Controls.Add(removedChild);

        IDisposable scope = root.SuspendPainting(LayoutSuspendTraversal.TargetAndDescendants);
        root.Controls.Add(addedChild);
        root.Controls.Remove(removedChild);

        Assert.Equal((byte)1, root.LayoutSuspendCount);
        Assert.Equal((byte)1, removedChild.LayoutSuspendCount);
        Assert.Equal((byte)0, addedChild.LayoutSuspendCount);

        scope.Dispose();

        Assert.Equal((byte)0, root.LayoutSuspendCount);
        Assert.Equal((byte)0, removedChild.LayoutSuspendCount);
        Assert.Equal((byte)0, addedChild.LayoutSuspendCount);
    }

    [WinFormsFact]
    public void SuspendPainting_LayoutScopeInsidePaintingOnlyScope_InvalidatesWhenOuterScopeEnds()
    {
        // An inner layout scope resumes its layout when it ends, but the target is invalidated only once,
        // when the outer painting-only scope ends.
        using Control root = new();
        using Control child = new();
        root.Controls.Add(child);
        root.CreateControl();
        List<string> events = [];
        root.Layout += (sender, e) => events.Add("layout");
        root.Invalidated += (sender, e) => events.Add("invalidated");

        IDisposable outerScope = root.SuspendPainting();
        IDisposable innerScope = root.SuspendPainting(LayoutSuspendTraversal.TargetAndDescendants);
        root.PerformLayout();

        Assert.Empty(events);

        innerScope.Dispose();

        Assert.Equal(["layout"], events);
        Assert.Equal((byte)0, root.LayoutSuspendCount);
        Assert.Equal((byte)0, child.LayoutSuspendCount);
        Assert.True(root.IsUpdating());

        outerScope.Dispose();

        Assert.Equal(["layout", "invalidated"], events);
        Assert.False(root.IsUpdating());
    }

    [WinFormsFact]
    public void SuspendPainting_PaintingOnlyScopeInsideLayoutScope_LaysOutAndInvalidatesWhenOuterScopeEnds()
    {
        // Ending an inner painting-only scope neither runs the deferred layout nor invalidates; both
        // happen, layout first, when the outer layout scope ends.
        using Control root = new();
        root.CreateControl();
        List<string> events = [];
        root.Layout += (sender, e) => events.Add("layout");
        root.Invalidated += (sender, e) => events.Add("invalidated");

        IDisposable outerScope = root.SuspendPainting(LayoutSuspendTraversal.TargetOnly);
        IDisposable innerScope = root.SuspendPainting();
        root.PerformLayout();

        innerScope.Dispose();

        Assert.Empty(events);
        Assert.Equal((byte)1, root.LayoutSuspendCount);
        Assert.True(root.IsUpdating());

        outerScope.Dispose();

        Assert.Equal(["layout", "invalidated"], events);
        Assert.Equal((byte)0, root.LayoutSuspendCount);
        Assert.False(root.IsUpdating());
    }

    [WinFormsFact]
    public void SuspendPainting_LayoutScopesDisposedOutOfOrder_InvalidateWhenLastScopeEnds()
    {
        // Ending the outer scope first releases only its own layout suspensions; the final
        // invalidation waits for the last remaining scope.
        using Control root = new();
        using Control child = new();
        root.Controls.Add(child);
        root.CreateControl();
        int invalidatedCallCount = 0;
        root.Invalidated += (sender, e) => invalidatedCallCount++;

        IDisposable outerScope = root.SuspendPainting(LayoutSuspendTraversal.TargetOnly);
        IDisposable innerScope = root.SuspendPainting(LayoutSuspendTraversal.TargetAndDescendants);

        Assert.Equal((byte)2, root.LayoutSuspendCount);
        Assert.Equal((byte)1, child.LayoutSuspendCount);

        outerScope.Dispose();

        Assert.Equal((byte)1, root.LayoutSuspendCount);
        Assert.Equal((byte)1, child.LayoutSuspendCount);
        Assert.Equal(0, invalidatedCallCount);
        Assert.True(root.IsUpdating());

        innerScope.Dispose();

        Assert.Equal((byte)0, root.LayoutSuspendCount);
        Assert.Equal((byte)0, child.LayoutSuspendCount);
        Assert.Equal(1, invalidatedCallCount);
        Assert.False(root.IsUpdating());
    }

    [WinFormsFact]
    public void SuspendPainting_ChildScopeInsideParentScope_InvalidatesEachTargetWhenItsOwnScopesEnd()
    {
        // Painting suspension is counted per target: a child's own scope invalidates the child when it
        // ends, while the parent, still suspended, is invalidated only when its own scope ends.
        using Control root = new();
        using Control child = new();
        root.Controls.Add(child);
        root.CreateControl();
        child.CreateControl();
        int rootInvalidatedCallCount = 0;
        int childInvalidatedCallCount = 0;
        root.Invalidated += (sender, e) => rootInvalidatedCallCount++;
        child.Invalidated += (sender, e) => childInvalidatedCallCount++;

        IDisposable rootScope = root.SuspendPainting(LayoutSuspendTraversal.TargetAndDescendants);
        IDisposable childScope = child.SuspendPainting();

        childScope.Dispose();

        Assert.Equal(1, childInvalidatedCallCount);
        Assert.Equal(0, rootInvalidatedCallCount);
        Assert.False(child.IsUpdating());
        Assert.True(root.IsUpdating());
        Assert.Equal((byte)1, child.LayoutSuspendCount);

        rootScope.Dispose();

        Assert.Equal(1, rootInvalidatedCallCount);
        Assert.False(root.IsUpdating());
        Assert.Equal((byte)0, root.LayoutSuspendCount);
        Assert.Equal((byte)0, child.LayoutSuspendCount);
    }

    /// <summary>
    ///  Records painting suspension calls without deriving from <see cref="Control"/>.
    /// </summary>
    private sealed class RecordingSuspendPaintingTarget : ISupportSuspendPainting
    {
        public int BeginCallCount { get; private set; }

        public int EndCallCount { get; private set; }

        public void BeginSuspendPainting() => BeginCallCount++;

        public void EndSuspendPainting() => EndCallCount++;
    }
}
#endif
