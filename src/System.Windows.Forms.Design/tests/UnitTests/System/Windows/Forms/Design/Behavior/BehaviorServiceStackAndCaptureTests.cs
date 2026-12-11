// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.ComponentModel.Design;

namespace System.Windows.Forms.Design.Behavior.Tests;

/// <summary>
///  Exercises behavior dispatch, stack traversal, and capture in a hidden designer.
/// </summary>
public class BehaviorServiceStackAndCaptureTests
{
    [WinFormsFact]
    public void PushAndPop_CurrentBehaviorReceivesCommandAndRestoresPreviousBehavior()
    {
        // A pushed behavior takes over command lookup until it is popped.
        using DesignerFixture fixture = new();
        BehaviorService service = fixture.Service;
        MenuCommand fallback = new(null, StandardCommands.Copy);
        fixture.Commands.AddCommand(fallback);
        RecordingBehavior bottom = new();
        RecordingBehavior top = new();

        Assert.Null(service.CurrentBehavior);
        Assert.Same(fallback, fixture.Commands.FindCommand(StandardCommands.Copy));

        service.PushBehavior(bottom);
        service.PushBehavior(top);
        Assert.Same(top, service.CurrentBehavior);
        Assert.Same(top.Command, fixture.Commands.FindCommand(StandardCommands.Copy));

        top.HandlesCopy = false;
        Assert.Same(fallback, fixture.Commands.FindCommand(StandardCommands.Copy));

        Assert.Same(top, service.PopBehavior(top));
        Assert.Same(bottom, service.CurrentBehavior);
        Assert.Same(bottom.Command, fixture.Commands.FindCommand(StandardCommands.Copy));

        Assert.Same(bottom, service.PopBehavior(bottom));
        Assert.Null(service.CurrentBehavior);
        Assert.Same(fallback, fixture.Commands.FindCommand(StandardCommands.Copy));
    }

    [WinFormsFact]
    public void PushBehavior_DuringCaptureNotifiesPreviousOwnerWithoutCapturing()
    {
        // An ordinary push ends the previous behavior's managed capture without making the new behavior an owner.
        using DesignerFixture fixture = new();
        BehaviorService service = fixture.Service;
        Control window = service.AdornerWindowControl;
        RecordingBehavior owner = new();
        RecordingBehavior current = new();

        service.PushCaptureBehavior(owner);
        Assert.True(window.Capture);
        Assert.True(service.HasCapture);

        service.PushBehavior(current);
        Assert.Same(current, service.CurrentBehavior);
        Assert.False(service.HasCapture);
        Assert.Equal(1, owner.LossCount);

        window.Capture = false;
        Assert.Equal(1, owner.LossCount);
        Assert.Equal(0, current.LossCount);
    }

    [WinFormsFact]
    public void GetNextBehavior_TraversesStackAndBypassesRemovedMiddleBehavior()
    {
        // Removing a behavior from the middle leaves the current behavior in place and updates its parent.
        using DesignerFixture fixture = new();
        BehaviorService service = fixture.Service;
        Behavior bottom = new RecordingBehavior();
        Behavior middle = new RecordingBehavior();
        Behavior top = new RecordingBehavior();

        Assert.Null(service.GetNextBehavior(top));
        service.PushBehavior(bottom);
        service.PushBehavior(middle);
        service.PushBehavior(top);
        Assert.Same(middle, service.GetNextBehavior(top));
        Assert.Same(bottom, service.GetNextBehavior(middle));
        Assert.Null(service.GetNextBehavior(bottom));

        Assert.Same(middle, service.PopBehavior(middle));
        Assert.Same(top, service.CurrentBehavior);
        Assert.Same(bottom, service.GetNextBehavior(top));
        Assert.Null(service.GetNextBehavior(middle));
    }

    [WinFormsFact]
    public void PopBehavior_EmptyStackThrowsAndMissingBehaviorLeavesStackIntact()
    {
        // An empty pop throws, but a missing behavior in a nonempty stack does not evict the current behavior.
        using DesignerFixture fixture = new();
        BehaviorService service = fixture.Service;
        Behavior missing = new RecordingBehavior();
        Behavior current = new RecordingBehavior();

        Assert.Throws<InvalidOperationException>(() => service.PopBehavior(missing));
        Assert.Null(service.CurrentBehavior);

        service.PushBehavior(current);
        using (new NoAssertContext())
        {
            Assert.Null(service.PopBehavior(missing));
        }

        Assert.Same(current, service.CurrentBehavior);
        Assert.Same(current, service.PopBehavior(current));
        Assert.Null(service.CurrentBehavior);
    }

    [WinFormsFact]
    public void PushCaptureBehavior_WindowLosesCaptureWithoutPoppingBehavior()
    {
        // Releasing native capture notifies only the owner once; the owner remains on the stack.
        using DesignerFixture fixture = new();
        BehaviorService service = fixture.Service;
        Control window = service.AdornerWindowControl;
        RecordingBehavior previous = new();
        RecordingBehavior owner = new();
        service.PushBehavior(previous);

        service.PushCaptureBehavior(owner);
        Assert.Same(owner, service.CurrentBehavior);
        Assert.True(window.Capture);

        window.Capture = false;
        Assert.False(window.Capture);
        Assert.False(service.HasCapture);
        Assert.Equal(1, owner.LossCount);
        Assert.Equal(0, previous.LossCount);
        Assert.Same(owner, service.CurrentBehavior);

        Assert.Same(owner, service.PopBehavior(owner));
        Assert.Same(previous, service.CurrentBehavior);
        Assert.Equal(1, owner.LossCount);
    }

    [WinFormsFact]
    public void PushCaptureBehavior_ReplacesOwnerAndPopReleasesCapture()
    {
        // Replacing a capture owner notifies it immediately; popping the replacement does not recapture.
        using DesignerFixture fixture = new();
        BehaviorService service = fixture.Service;
        Control window = service.AdornerWindowControl;
        RecordingBehavior previous = new();
        RecordingBehavior owner = new();

        service.PushCaptureBehavior(previous);
        service.PushCaptureBehavior(owner);
        Assert.Same(owner, service.CurrentBehavior);
        Assert.True(window.Capture);
        Assert.Equal(1, previous.LossCount);
        Assert.Equal(0, owner.LossCount);

        Assert.Same(owner, service.PopBehavior(owner));
        Assert.Same(previous, service.CurrentBehavior);
        Assert.False(window.Capture);
        Assert.False(service.HasCapture);
        Assert.Equal(1, previous.LossCount);
        Assert.Equal(1, owner.LossCount);
    }

    [WinFormsFact]
    public void Dispose_WhileCapturingDestroysWindowAndClearsCapture()
    {
        // Disposing the service with capture still active releases the window and notifies the owner.
        using DesignerFixture fixture = new();
        BehaviorService service = fixture.Service;
        Control window = service.AdornerWindowControl;
        RecordingBehavior owner = new();

        service.PushCaptureBehavior(owner);
        Assert.True(window.Capture);
        Assert.True(service.HasCapture);

        service.Dispose();

        Assert.True(window.IsDisposed);
        Assert.False(window.IsHandleCreated);
        Assert.False(service.HasCapture);
        Assert.Equal(1, owner.LossCount);
    }

    [WinFormsFact]
    public void Dispose_CaptureLossCallbackCannotReenterDisposalOrReacquireCapture()
    {
        // The capture-loss callback can dispose again, but it cannot reacquire capture during teardown.
        using DesignerFixture fixture = new();
        BehaviorService service = fixture.Service;
        Control window = service.AdornerWindowControl;
        Exception? captureError = null;
        bool windowDisposedInCallback = true;
        RecordingBehavior owner = new()
        {
            CaptureLost = () =>
            {
                service.Dispose();
                windowDisposedInCallback = window.IsDisposed;
                captureError = Record.Exception(() => service.PushCaptureBehavior(new RecordingBehavior()));
            }
        };

        service.PushCaptureBehavior(owner);
        service.Dispose();

        Assert.False(windowDisposedInCallback);
        Assert.IsType<ObjectDisposedException>(captureError);
        Assert.True(window.IsDisposed);
        Assert.False(service.HasCapture);
        Assert.Equal(1, owner.LossCount);
    }

    [WinFormsFact]
    public void PushCaptureBehavior_PreviousOwnerDisposesServiceDuringHandoff()
    {
        // If the previous owner disposes the service during handoff, the replacement never receives capture.
        using DesignerFixture fixture = new();
        BehaviorService service = fixture.Service;
        RecordingBehavior owner = new() { CaptureLost = service.Dispose };
        RecordingBehavior replacement = new();

        service.PushCaptureBehavior(owner);
        Assert.True(service.HasCapture);

        Assert.Throws<ObjectDisposedException>(() => service.PushCaptureBehavior(replacement));
        Assert.True(service.AdornerWindowControl.IsDisposed);
        Assert.False(service.HasCapture);
        Assert.Equal(1, owner.LossCount);
        Assert.Equal(0, replacement.LossCount);
    }

    [WinFormsFact]
    public void Dispose_OverlayServiceLookupFailsStillCleansUpWindowAndMenuService()
    {
        // A designer service failure must surface without leaving the adorner window or command wrapper active.
        using DesignerFixture fixture = new();
        BehaviorService service = fixture.Service;
        Control window = service.AdornerWindowControl;
        service.PushCaptureBehavior(new RecordingBehavior());
        Assert.True(window.IsHandleCreated);
        InvalidOperationException error = new();
        fixture.Host.RemoveService(typeof(IOverlayService));
        fixture.Host.AddService(typeof(IOverlayService), (_, _) => throw error);

        Assert.Same(error, Assert.Throws<InvalidOperationException>(service.Dispose));

        Assert.True(window.IsDisposed);
        Assert.False(window.IsHandleCreated);
        Assert.False(service.HasCapture);
        Assert.Same(fixture.OriginalCommands, fixture.Host.GetService(typeof(IMenuCommandService)));
    }

    /// <summary>
    ///  Identifies the command recipient and tracks capture-loss notifications.
    /// </summary>
    private sealed class RecordingBehavior : Behavior
    {
        public MenuCommand Command { get; } = new(null, StandardCommands.Copy);

        public bool HandlesCopy { get; set; } = true;

        public Action? CaptureLost { get; init; }

        public int LossCount { get; private set; }

        /// <inheritdoc/>
        public override MenuCommand? FindCommand(CommandID commandId)
            => HandlesCopy && StandardCommands.Copy.Equals(commandId) ? Command : null;

        /// <inheritdoc/>
        public override void OnLoseCapture(Glyph? g, EventArgs e)
        {
            LossCount++;
            CaptureLost?.Invoke();
        }
    }

    /// <summary>
    ///  Hosts the service in a designer frame without showing or activating a window.
    /// </summary>
    private sealed class DesignerFixture : IDisposable
    {
        private readonly DesignSurface _surface = new(typeof(RootComponent));
        private readonly DesignerFrame _frame;

        public DesignerFixture()
        {
            Host = Assert.IsAssignableFrom<IDesignerHost>(_surface.GetService(typeof(IDesignerHost)));
            ISite site = Assert.IsAssignableFrom<ISite>(Host.RootComponent.Site);
            _frame = new(site) { Visible = false };
            Host.AddService(typeof(IOverlayService), _frame);
            OriginalCommands = new(site);
            Host.AddService(typeof(IMenuCommandService), OriginalCommands);
            Service = new(site, _frame);
            Service.AdornerWindowControl.Visible = false;
            Commands = Assert.IsAssignableFrom<IMenuCommandService>(site.GetService(typeof(IMenuCommandService)));
        }

        public BehaviorService Service { get; }

        public IDesignerHost Host { get; }

        public MenuCommandService OriginalCommands { get; }

        public IMenuCommandService Commands { get; }

        public void Dispose()
        {
            Service.Dispose();
            _frame.Dispose();
            _surface.Dispose();
        }
    }

    /// <summary>
    ///  Provides a root component without initializing the visual document designer.
    /// </summary>
    [Designer(typeof(RootDesigner), typeof(IRootDesigner))]
    private sealed class RootComponent : Component;

    /// <summary>
    ///  Hosts a component without creating a design view.
    /// </summary>
    private sealed class RootDesigner : ComponentDesigner, IRootDesigner
    {
        public ViewTechnology[] SupportedTechnologies => [ViewTechnology.Default];

        public object GetView(ViewTechnology technology)
            => throw new NotSupportedException();
    }
}
