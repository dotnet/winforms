// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.Tests;

#if NET11_0_OR_GREATER
/// <summary>
///  Verifies that painting scopes unwind partial acquisitions and report cleanup failures.
/// </summary>
public class SuspendPaintingFailureUnwindTests
{
    [WinFormsFact]
    public void SuspendPainting_WhenBeginThrowsWithLayoutSelection_PreservesOuterSuspension()
    {
        // A failed inner painting acquisition must release its own suspension without starting layout.
        using CallbackControl control = new();
        using IDisposable outerScope = control.SuspendPainting();
        InvalidOperationException beginFailure = new();
        List<int> resumeCounts = [];
        int layoutAcquisitions = 0;
        control.PaintingSuspended = () => throw beginFailure;
        control.PaintingResumed = () => resumeCounts.Add(control.SuspendPaintingCount);
        control.LayoutSuspended = () => layoutAcquisitions++;

        Assert.Same(beginFailure, Assert.Throws<InvalidOperationException>(
            () => control.SuspendPainting(LayoutSuspendTraversal.TargetOnly)));
        Assert.Equal([1], resumeCounts);
        Assert.Equal(1, control.SuspendPaintingCount);
        Assert.True(control.IsUpdating());
        Assert.Equal(0, layoutAcquisitions);
        Assert.Equal((byte)0, control.LayoutSuspendCount);

        outerScope.Dispose();

        Assert.Equal([1, 0], resumeCounts);
        Assert.Equal(0, control.SuspendPaintingCount);
        Assert.False(control.IsUpdating());
        Assert.False(control.IsHandleCreated);
    }

    [WinFormsFact]
    public void SuspendPainting_WhenPaintingAcquisitionAndRollbackThrow_ReportsBothExceptions()
    {
        // With no layout selection, a failed painting acquisition still reports a failure from its rollback.
        InvalidOperationException beginFailure = new();
        InvalidOperationException endFailure = new();
        using CallbackControl control = new()
        {
            PaintingSuspended = () => throw beginFailure,
            PaintingResumed = () => throw endFailure
        };

        var exception = Assert.Throws<AggregateException>(() => control.SuspendPainting());

        Assert.Collection(
            exception.InnerExceptions,
            failure => Assert.Same(beginFailure, failure),
            failure => Assert.Same(endFailure, failure));
        Assert.Equal(0, control.SuspendPaintingCount);
        Assert.False(control.IsUpdating());
        Assert.False(control.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SuspendPainting_WhenSelectedLayoutAcquisitionThrows_UnwindsInReverseOrder(bool rollbackThrows)
    {
        // Release only layouts that reached suspension, even if a resume callback subsequently fails.
        using CallbackControl root = new();
        using CallbackControl first = new();
        using CallbackControl excluded = new();
        using CallbackControl failing = new();
        using CallbackControl later = new();
        root.Controls.AddRange([first, excluded, failing, later]);
        using Control.SuspendLayoutScope excludedLayout = new(excluded);
        using Control.SuspendLayoutScope laterLayout = new(later);

        InvalidOperationException acquisitionFailure = new();
        InvalidOperationException layoutResumeFailure = new();
        InvalidOperationException paintingResumeFailure = new();
        List<string> calls = [];
        root.LayoutSuspended = () => calls.Add("suspend root");
        first.LayoutSuspended = () => calls.Add("suspend first");
        failing.LayoutSuspended = () =>
        {
            calls.Add("suspend failing");
            throw acquisitionFailure;
        };
        failing.LayoutResuming = () =>
        {
            calls.Add("resume failing");
            if (rollbackThrows)
            {
                throw layoutResumeFailure;
            }
        };
        first.LayoutResuming = () => calls.Add("resume first");
        root.LayoutResuming = () => calls.Add("resume root");
        root.PaintingResumed = () =>
        {
            calls.Add("resume painting");
            if (rollbackThrows)
            {
                throw paintingResumeFailure;
            }
        };
        Action acquire = () => root.SuspendPainting(control => control != excluded);

        if (rollbackThrows)
        {
            var exception = Assert.Throws<AggregateException>(acquire);
            Assert.Collection(
                exception.InnerExceptions,
                failure => Assert.Same(acquisitionFailure, failure),
                failure => Assert.Same(layoutResumeFailure, failure),
                failure => Assert.Same(paintingResumeFailure, failure));
        }
        else
        {
            Assert.Same(acquisitionFailure, Assert.Throws<InvalidOperationException>(acquire));
        }

        Assert.Equal(
            ["suspend root", "suspend first", "suspend failing", "resume failing", "resume first", "resume root", "resume painting"],
            calls);
        Assert.Equal((byte)0, root.LayoutSuspendCount);
        Assert.Equal((byte)0, first.LayoutSuspendCount);
        Assert.Equal((byte)0, failing.LayoutSuspendCount);
        Assert.Equal((byte)1, excluded.LayoutSuspendCount);
        Assert.Equal((byte)1, later.LayoutSuspendCount);
        Assert.Equal(0, root.SuspendPaintingCount);
        Assert.False(root.IsUpdating());

        int layouts = 0;
        failing.Layout += (_, _) => layouts++;
        failing.PerformLayout();
        Assert.Equal(1, layouts);
        Assert.All(new[] { root, first, excluded, failing, later }, control => Assert.False(control.IsHandleCreated));
    }

    [WinFormsFact]
    public void Dispose_WhenLayoutResumeReenters_ResumesEachControlOnce()
    {
        // Disposing inside the first resume callback must not run any of the remaining cleanup twice.
        using CallbackControl root = new();
        using CallbackControl child = new();
        root.Controls.Add(child);
        using IDisposable scope = root.SuspendPainting(LayoutSuspendTraversal.TargetAndDescendants);
        List<string> calls = [];
        child.LayoutResuming = () =>
        {
            calls.Add("resume child");
            if (calls.Count == 1)
            {
                scope.Dispose();
                Assert.Equal(1, root.SuspendPaintingCount);
                Assert.Equal((byte)1, root.LayoutSuspendCount);
            }
        };
        root.LayoutResuming = () => calls.Add("resume root");
        root.PaintingResumed = () => calls.Add("resume painting");

        scope.Dispose();
        scope.Dispose();

        Assert.Equal(["resume child", "resume root", "resume painting"], calls);
        Assert.Equal((byte)0, child.LayoutSuspendCount);
        Assert.Equal((byte)0, root.LayoutSuspendCount);
        Assert.Equal(0, root.SuspendPaintingCount);
        Assert.False(root.IsUpdating());
        Assert.False(root.IsHandleCreated);
    }

    [WinFormsFact]
    public void Dispose_WhenMultipleResumeCallbacksThrow_ReportsEveryFailureAndStaysDisposed()
    {
        // Each failing callback must be reported, without retries during or after the failing Dispose.
        using CallbackControl root = new();
        using CallbackControl child = new();
        root.Controls.Add(child);
        using IDisposable scope = root.SuspendPainting(LayoutSuspendTraversal.TargetAndDescendants);
        InvalidOperationException childFailure = new();
        InvalidOperationException rootFailure = new();
        InvalidOperationException paintingFailure = new();
        child.LayoutResuming = () => throw childFailure;
        root.LayoutResuming = () => throw rootFailure;
        int paintingResumeCalls = 0;
        root.PaintingResumed = () =>
        {
            if (++paintingResumeCalls == 1)
            {
                scope.Dispose();
            }

            throw paintingFailure;
        };

        var exception = Assert.Throws<AggregateException>(scope.Dispose);

        Assert.Collection(
            exception.InnerExceptions,
            failure => Assert.Same(childFailure, failure),
            failure => Assert.Same(rootFailure, failure),
            failure => Assert.Same(paintingFailure, failure));
        scope.Dispose();
        Assert.Equal(1, paintingResumeCalls);
        Assert.Equal((byte)0, child.LayoutSuspendCount);
        Assert.Equal((byte)0, root.LayoutSuspendCount);
        Assert.Equal(0, root.SuspendPaintingCount);
        Assert.False(root.IsUpdating());
        Assert.False(root.IsHandleCreated);
    }

    /// <summary>
    ///  Runs test callbacks at the layout and painting suspension hooks.
    /// </summary>
    private sealed class CallbackControl : Control
    {
        internal Action? LayoutSuspended { get; set; }

        internal Action? LayoutResuming { get; set; }

        internal Action? PaintingSuspended { get; set; }

        internal Action? PaintingResumed { get; set; }

        /// <inheritdoc/>
        internal override void OnLayoutSuspended()
        {
            base.OnLayoutSuspended();
            if (!Disposing)
            {
                LayoutSuspended?.Invoke();
            }
        }

        /// <inheritdoc/>
        internal override void OnLayoutResuming(bool performLayout)
        {
            base.OnLayoutResuming(performLayout);
            if (!Disposing)
            {
                LayoutResuming?.Invoke();
            }
        }

        /// <inheritdoc/>
        protected override void BeginSuspendPaintingCore()
        {
            base.BeginSuspendPaintingCore();
            PaintingSuspended?.Invoke();
        }

        /// <inheritdoc/>
        protected override void EndSuspendPaintingCore()
        {
            base.EndSuspendPaintingCore();
            PaintingResumed?.Invoke();
        }
    }
}
#endif
