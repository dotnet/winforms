// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Windows.Forms.Layout;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests how SuspendLayout, ResumeLayout and PerformLayout defer, replay and recover layout requests.
/// </summary>
public class ControlLayoutSuspensionTests
{
    [WinFormsTheory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void Control_ResumeLayout_NestedWithMixedArguments_OutermostResumeDecidesLayout(bool innerPerformLayout, bool outerPerformLayout)
    {
        // Only the call that balances nested suspensions can run the deferred layout, and only when it asks to.
        using Control control = new();
        using Control affectedControl = new();
        List<(Control? AffectedControl, string? AffectedProperty)> layouts = [];
        control.Layout += (sender, e) => layouts.Add((e.AffectedControl, e.AffectedProperty));

        control.SuspendLayout();
        control.SuspendLayout();
        control.PerformLayout(affectedControl, nameof(Control.Bounds));

        control.ResumeLayout(innerPerformLayout);
        Assert.Empty(layouts);

        control.ResumeLayout(outerPerformLayout);
        if (outerPerformLayout)
        {
            (Control? actualControl, string? actualProperty) = Assert.Single(layouts);
            Assert.Same(affectedControl, actualControl);
            Assert.Equal(nameof(Control.Bounds), actualProperty);
        }
        else
        {
            Assert.Empty(layouts);
        }

        Assert.False(control.IsHandleCreated);
    }

    [WinFormsFact]
    public void Control_ResumeLayout_AfterResumeWithoutLayout_NewSuspensionUsesNewestRequest()
    {
        // A request left pending by ResumeLayout(false) is replaced by the first request of the next suspension.
        using Control control = new();
        using Control staleControl = new();
        using Control currentControl = new();
        List<(Control? AffectedControl, string? AffectedProperty)> layouts = [];
        control.Layout += (sender, e) => layouts.Add((e.AffectedControl, e.AffectedProperty));

        control.SuspendLayout();
        control.PerformLayout(staleControl, nameof(Control.Margin));
        control.ResumeLayout(performLayout: false);
        Assert.Empty(layouts);

        control.SuspendLayout();
        control.PerformLayout(currentControl, nameof(Control.Padding));
        Assert.Empty(layouts);

        control.ResumeLayout(performLayout: true);

        (Control? actualControl, string? actualProperty) = Assert.Single(layouts);
        Assert.Same(currentControl, actualControl);
        Assert.Equal(nameof(Control.Padding), actualProperty);
        Assert.False(control.IsHandleCreated);
    }

    [WinFormsFact]
    public void Control_SuspendLayout_AfterUnbalancedResume_StillDefersLayout()
    {
        // A surplus ResumeLayout call must not offset a later SuspendLayout, so the next request is still deferred.
        using Control control = new();
        using Control affectedControl = new();
        List<(Control? AffectedControl, string? AffectedProperty)> layouts = [];
        control.Layout += (sender, e) => layouts.Add((e.AffectedControl, e.AffectedProperty));

        control.ResumeLayout();
        control.ResumeLayout(performLayout: false);

        control.SuspendLayout();
        control.PerformLayout(affectedControl, nameof(Control.Size));
        Assert.Empty(layouts);

        control.ResumeLayout();

        (Control? actualControl, string? actualProperty) = Assert.Single(layouts);
        Assert.Same(affectedControl, actualControl);
        Assert.Equal(nameof(Control.Size), actualProperty);
        Assert.False(control.IsHandleCreated);
    }

    [WinFormsFact]
    public void Control_PerformLayout_LayoutEngineThrows_PropagatesAndLayoutRecovers()
    {
        // An exception from a custom layout engine reaches the caller without leaving the control suspended.
        using CustomLayoutEngineControl control = new();
        using Control failedControl = new();
        using Control immediateControl = new();
        using Control deferredControl = new();
        InvalidOperationException expected = new();
        bool throwFromEngine = true;
        List<(Control? AffectedControl, string? AffectedProperty)> engineLayouts = [];
        control.SetLayoutEngine(new CallbackLayoutEngine
        {
            Arrange = (container, args) =>
            {
                Assert.Same(control, container);
                engineLayouts.Add((args.AffectedControl, args.AffectedProperty));
                if (throwFromEngine)
                {
                    throw expected;
                }

                return false;
            }
        });

        InvalidOperationException actual = Assert.Throws<InvalidOperationException>(
            () => control.PerformLayout(failedControl, nameof(Control.Location)));
        Assert.Same(expected, actual);
        Assert.Equal([(failedControl, nameof(Control.Location))], engineLayouts);

        throwFromEngine = false;
        control.PerformLayout(immediateControl, nameof(Control.Width));
        Assert.Equal([(failedControl, nameof(Control.Location)), (immediateControl, nameof(Control.Width))], engineLayouts);

        control.SuspendLayout();
        control.PerformLayout(deferredControl, nameof(Control.Height));
        Assert.Equal(2, engineLayouts.Count);

        control.ResumeLayout();

        Assert.Equal(3, engineLayouts.Count);
        Assert.Equal((deferredControl, nameof(Control.Height)), engineLayouts[2]);
        Assert.False(control.IsHandleCreated);
    }

    [WinFormsFact]
    public void Control_ResumeLayout_LayoutHandlerThrowsDuringDeferredLayout_PropagatesAndLayoutRecovers()
    {
        // An exception from a Layout handler while replaying a deferred request ends the suspension, so later requests lay out immediately.
        using Control control = new();
        using Control deferredControl = new();
        using Control immediateControl = new();
        InvalidOperationException expected = new();
        bool throwFromHandler = true;
        List<(Control? AffectedControl, string? AffectedProperty)> layouts = [];
        control.Layout += (sender, e) =>
        {
            layouts.Add((e.AffectedControl, e.AffectedProperty));
            if (throwFromHandler)
            {
                throw expected;
            }
        };

        control.SuspendLayout();
        control.PerformLayout(deferredControl, nameof(Control.Anchor));
        Assert.Empty(layouts);

        InvalidOperationException actual = Assert.Throws<InvalidOperationException>(() => control.ResumeLayout(performLayout: true));
        Assert.Same(expected, actual);
        Assert.Equal([(deferredControl, nameof(Control.Anchor))], layouts);

        throwFromHandler = false;
        control.PerformLayout(immediateControl, nameof(Control.Dock));
        Assert.Equal([(deferredControl, nameof(Control.Anchor)), (immediateControl, nameof(Control.Dock))], layouts);
        Assert.False(control.IsHandleCreated);
    }

    [WinFormsFact]
    public void Control_ResumeLayout_LayoutHandlerThrowsDuringDeferredLayout_FailedRequestIsNotReplayed()
    {
        // After a deferred layout fails, a later suspension without new requests has nothing pending to replay.
        using Control control = new();
        using Control deferredControl = new();
        int layoutCallCount = 0;
        control.Layout += (sender, e) =>
        {
            layoutCallCount++;
            throw new InvalidOperationException();
        };

        control.SuspendLayout();
        control.PerformLayout(deferredControl, nameof(Control.Anchor));
        Assert.Throws<InvalidOperationException>(() => control.ResumeLayout(performLayout: true));
        Assert.Equal(1, layoutCallCount);

        control.SuspendLayout();
        control.ResumeLayout(performLayout: true);

        Assert.Equal(1, layoutCallCount);
        Assert.False(control.IsHandleCreated);
    }

    private sealed class CallbackLayoutEngine : LayoutEngine
    {
        public Func<object, LayoutEventArgs, bool>? Arrange { get; init; }

        public override bool Layout(object container, LayoutEventArgs layoutEventArgs)
            => Arrange?.Invoke(container, layoutEventArgs) ?? false;
    }

    private sealed class CustomLayoutEngineControl : Control
    {
        private LayoutEngine? _layoutEngine;

        public void SetLayoutEngine(LayoutEngine layoutEngine) => _layoutEngine = layoutEngine;

        public override LayoutEngine LayoutEngine => _layoutEngine ?? base.LayoutEngine;
    }
}
