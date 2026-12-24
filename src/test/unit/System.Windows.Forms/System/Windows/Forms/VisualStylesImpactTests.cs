// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Verifies the rendering work selected by the visual styles extension hooks.
/// </summary>
[Collection(nameof(VisualStylesInheritanceTests))]
public class VisualStylesImpactTests
{
    private static readonly Size s_classicSize = new(20, 30);
    private static readonly Size s_modernSize = new(40, 50);

    // Scenario: a frame-only update performs a native frame recalculation after updating styles without recreating the handle.
    [WinFormsFact]
    public void Control_VisualStylesMode_NonClientImpactRefreshesExistingFrame()
    {
        using SystemVisualSettingsTestScope settings = new(clientAreaAnimationEnabled: true);
        using FrameImpactControl control = new() { VisualStylesMode = VisualStylesMode.Classic };
        nint handle = control.Handle;
        int? frameCalculationsAfterStyles = null;
        int destroyed = 0;
        control.StyleChanged += (_, _) => frameCalculationsAfterStyles = control.FrameCalculations;
        control.HandleDestroyed += (_, _) => destroyed++;

        control.VisualStylesMode = VisualStylesMode.Net11;

        Assert.NotNull(frameCalculationsAfterStyles);
        Assert.True(control.FrameCalculations > frameCalculationsAfterStyles.Value);
        Assert.Equal(0, destroyed);
        Assert.True(control.IsHandleCreated);
        Assert.Equal(handle, control.Handle);
    }

    // Scenario: a change in renderer metrics invalidates cached preferred size before notifying subscribers.
    [WinFormsFact]
    public void Control_VisualStylesMode_MetricsImpactClearsPreferredSizeBeforeEvent()
    {
        using SystemVisualSettingsTestScope settings = new(clientAreaAnimationEnabled: true);
        using PreferredSizeImpactControl control = new(recreate: false);
        Assert.Equal(s_classicSize, control.GetPreferredSize(Size.Empty));
        Size? sizeAtChange = null;
        control.VisualStylesModeChanged += (_, _) => sizeAtChange = control.GetPreferredSize(Size.Empty);

        control.VisualStylesMode = VisualStylesMode.Net11;

        Assert.Equal(s_modernSize, sizeAtChange);
        Assert.False(control.IsHandleCreated);
    }

    // Scenario: recreation replaces an existing native window before notifying subscribers, but never creates a missing one.
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Control_VisualStylesMode_RecreateImpactRecreatesOnlyExistingHandle(bool createHandle)
    {
        using SystemVisualSettingsTestScope settings = new(clientAreaAnimationEnabled: true);
        using PreferredSizeImpactControl control = new(recreate: true);
        if (createHandle)
        {
            _ = control.Handle;
        }

        Assert.Equal(s_classicSize, control.GetPreferredSize(Size.Empty));
        List<string> notifications = [];
        int layoutCount = 0;
        control.HandleDestroyed += (_, _) => notifications.Add(nameof(Control.HandleDestroyed));
        control.HandleCreated += (_, _) => notifications.Add(nameof(Control.HandleCreated));
        control.Layout += (_, _) => layoutCount++;
        control.VisualStylesModeChanged += (_, _) =>
        {
            notifications.Add(nameof(Control.VisualStylesModeChanged));
            Assert.Equal(createHandle, control.IsHandleCreated);
            Assert.Equal(s_modernSize, control.GetPreferredSize(Size.Empty));
        };

        control.VisualStylesMode = VisualStylesMode.Net11;

        string[] expected = createHandle
            ? [nameof(Control.HandleDestroyed), nameof(Control.HandleCreated), nameof(Control.VisualStylesModeChanged)]
            : [nameof(Control.VisualStylesModeChanged)];
        Assert.Equal(expected, notifications);
        Assert.True(layoutCount > 0);
        Assert.Equal(createHandle, control.IsHandleCreated);
    }

    // Scenario: a pinned renderer follows live high contrast and the impact hook receives the effective modes in both directions.
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Control_VisualStylesMode_PinnedDefaultTracksHighContrastBeforeNotification(bool createHandle)
    {
        using SystemVisualSettingsTestScope normalScope = new(clientAreaAnimationEnabled: true);
        SystemVisualSettings normal = SystemVisualSettingsTracker.CurrentSettings;
        using PinnedRendererControl control = new();
        if (createHandle)
        {
            _ = control.Handle;
        }

        int destroyed = 0;
        control.HandleDestroyed += (_, _) => destroyed++;
        Assert.Equal(VisualStylesMode.Inherit, control.VisualStylesMode);
        Assert.Equal(VisualStylesMode.Net11, control.RendererMode);
        Assert.Empty(control.Transitions);

        SystemVisualSettings highContrast;
        using (SystemVisualSettingsTestScope highContrastScope = new(
            clientAreaAnimationEnabled: true,
            highContrastEnabled: true))
        {
            highContrast = SystemVisualSettingsTracker.CurrentSettings;
            Assert.Equal(VisualStylesMode.Classic, control.RendererMode);
            Assert.Empty(control.Transitions);
            control.NotifyHighContrastChanged(normal, highContrast);
            Assert.Equal((VisualStylesMode.Net11, VisualStylesMode.Classic), Assert.Single(control.Transitions));
        }

        Assert.Equal(VisualStylesMode.Net11, control.RendererMode);
        Assert.Single(control.Transitions);
        control.NotifyHighContrastChanged(highContrast, normal);

        Assert.Equal(
            [(VisualStylesMode.Net11, VisualStylesMode.Classic), (VisualStylesMode.Classic, VisualStylesMode.Net11)],
            control.Transitions);
        Assert.Equal(VisualStylesMode.Inherit, control.VisualStylesMode);
        Assert.Equal(0, destroyed);
        Assert.Equal(createHandle, control.IsHandleCreated);
    }

    /// <summary>
    ///  Observes native non-client recalculations on a control requesting a frame update.
    /// </summary>
    private sealed class FrameImpactControl : Control
    {
        public int FrameCalculations { get; private set; }

        /// <inheritdoc/>
        protected override VisualStylesModeChangeImpact GetVisualStylesModeChangeImpact(
            VisualStylesMode oldMode,
            VisualStylesMode newMode)
            => VisualStylesModeChangeImpact.NonClientUpdate;

        /// <inheritdoc/>
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == (int)PInvokeCore.WM_NCCALCSIZE)
            {
                FrameCalculations++;
            }

            base.WndProc(ref m);
        }
    }

    /// <summary>
    ///  Uses normal preferred-size caching with fixed, DPI-independent sizes for two renderers.
    /// </summary>
    private sealed class PreferredSizeImpactControl : ContainerControl
    {
        private readonly bool _recreate;

        public PreferredSizeImpactControl(bool recreate)
        {
            _recreate = recreate;
            VisualStylesMode = VisualStylesMode.Classic;
        }

        /// <inheritdoc/>
        internal override Size GetPreferredSizeCore(Size proposedSize)
            => EffectiveVisualStylesMode == VisualStylesMode.Net11 ? s_modernSize : s_classicSize;

        /// <inheritdoc/>
        protected override VisualStylesModeChangeImpact GetVisualStylesModeChangeImpact(
            VisualStylesMode oldMode,
            VisualStylesMode newMode)
            => _recreate ? VisualStylesModeChangeImpact.Recreate : VisualStylesModeChangeImpact.Metrics;
    }

    /// <summary>
    ///  Pins a renderer and captures the effective mode arguments passed to the impact hook.
    /// </summary>
    private sealed class PinnedRendererControl : Control
    {
        public List<(VisualStylesMode Old, VisualStylesMode New)> Transitions { get; } = [];

        public VisualStylesMode RendererMode => EffectiveVisualStylesMode;

        /// <inheritdoc/>
        protected override VisualStylesMode DefaultVisualStylesMode
            => VisualStylesMode.Net11;

        public void NotifyHighContrastChanged(SystemVisualSettings oldSettings, SystemVisualSettings newSettings)
            => OnSystemVisualSettingsChanged(
                new SystemVisualSettingsChangedEventArgs(
                    oldSettings, newSettings, SystemVisualSettingsCategories.HighContrast));

        /// <inheritdoc/>
        protected override VisualStylesModeChangeImpact GetVisualStylesModeChangeImpact(
            VisualStylesMode oldMode,
            VisualStylesMode newMode)
        {
            Transitions.Add((oldMode, newMode));
            return VisualStylesModeChangeImpact.None;
        }
    }
}
