// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.ComponentModel.Design;
using System.Drawing;
using Moq;

namespace System.Windows.Forms.Design.Behavior.Tests;

/// <summary>
///  Exercises the extension callbacks and command routing provided by <see cref="Behavior"/>.
/// </summary>
public class BehaviorExtensionDispatchTests
{
    private static readonly Point s_location = new(12, 34);
    private const MouseButtons Button = MouseButtons.Right;
    private const int EscapeDragKeyState = 1; // MK_LBUTTON: the mouse button is still down when Escape is pressed.

    // Scenario: A behavior can operate without a service only when parent delegation is off.
    [Fact]
    public void Constructor_RequiresServiceOnlyForParentDelegation()
    {
        Assert.Throws<ArgumentException>("behaviorService", () => new DefaultBehavior(true, null));
        Assert.False(new DefaultBehavior(false, null).OnMouseEnter(null));
    }

    // Scenario: An absent or self-associated fallback does not consume input or change drag state.
    [WinFormsTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Callbacks_WithoutReceiver_LeaveInputUnhandled(bool hasGlyph, bool hasSelfBehavior)
    {
        DefaultBehavior behavior = new();
        TestGlyph? glyph = hasGlyph ? new(hasSelfBehavior ? behavior : null) : null;
        DragEventArgs drag = CreateDragArgs();
        GiveFeedbackEventArgs feedback = new(DragDropEffects.Copy, useDefaultCursors: true);
        QueryContinueDragEventArgs query = CreateQueryArgs();

        AssertMouseResults(behavior, glyph, expected: false);
        DispatchDragCallbacks(behavior, glyph, drag, feedback, query);

        Assert.Equal(DragDropEffects.None, drag.Effect);
        Assert.True(feedback.UseDefaultCursors);
        Assert.Equal(DragAction.Continue, query.Action);
        Assert.Same(Cursors.Default, behavior.Cursor);
        Assert.False(behavior.DisableAllCommands);
        Assert.Null(behavior.FindCommand(MenuCommands.KeyMoveLeft));
    }

    // Scenario: With no receiver, an active drag gets the default copy or move effect.
    [WinFormsFact]
    public void OnDragOver_WithoutReceiver_ReplacesActiveEffect()
    {
        DefaultBehavior behavior = new();
        DragEventArgs drag = new(
            data: null,
            keyState: 0,
            x: s_location.X,
            y: s_location.Y,
            allowedEffect: DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link,
            effect: DragDropEffects.Link);

        behavior.OnDragOver(null, drag);

        // The default reads current modifier keys; either effect is valid without injecting input.
        Assert.Contains(drag.Effect, new[] { DragDropEffects.Copy, DragDropEffects.Move });
    }

    // Scenario: The next behavior wins over the glyph, while a missing or disabled parent falls back to the glyph.
    [WinFormsTheory]
    [InlineData(true, true, true, true)]
    [InlineData(true, true, true, false)]
    [InlineData(true, true, false, true)]
    [InlineData(true, false, true, true)]
    [InlineData(true, false, true, false)]
    [InlineData(false, true, true, true)]
    [InlineData(false, true, true, false)]
    public void Callbacks_ForwardOriginalInputToSelectedBehavior(
        bool callParentBehavior, bool hasNextBehavior, bool hasGlyph, bool handled)
    {
        using DesignSurface surface = new();
        using DesignerFrame frame = new(Mock.Of<ISite>());
        using BehaviorService service = new(surface, frame);
        Mock<Behavior> next = new(MockBehavior.Strict);
        Mock<Behavior> associated = new(MockBehavior.Strict);
        TestGlyph? glyph = hasGlyph ? new(associated.Object) : null;
        DefaultBehavior behavior = new(callParentBehavior, service);
        if (hasNextBehavior)
        {
            service.PushBehavior(next.Object);
        }

        service.PushBehavior(behavior);
        Mock<Behavior> receiver = callParentBehavior && hasNextBehavior ? next : associated;
        DragEventArgs drag = CreateDragArgs();
        GiveFeedbackEventArgs feedback = new(DragDropEffects.Copy, useDefaultCursors: true);
        QueryContinueDragEventArgs query = CreateQueryArgs();
        receiver.Setup(b => b.OnMouseDoubleClick(glyph, Button, s_location)).Returns(handled);
        receiver.Setup(b => b.OnMouseDown(glyph, Button, s_location)).Returns(handled);
        receiver.Setup(b => b.OnMouseEnter(glyph)).Returns(handled);
        receiver.Setup(b => b.OnMouseHover(glyph, s_location)).Returns(handled);
        receiver.Setup(b => b.OnMouseLeave(glyph)).Returns(handled);
        receiver.Setup(b => b.OnMouseMove(glyph, Button, s_location)).Returns(handled);
        receiver.Setup(b => b.OnMouseUp(glyph, Button)).Returns(handled);
        receiver.Setup(b => b.OnDragEnter(glyph, drag));
        receiver.Setup(b => b.OnDragOver(glyph, drag)).Callback(() => drag.Effect = DragDropEffects.Copy);
        receiver.Setup(b => b.OnDragDrop(glyph, drag));
        receiver.Setup(b => b.OnDragLeave(glyph, EventArgs.Empty));
        receiver.Setup(b => b.OnGiveFeedback(glyph, feedback)).Callback(() => feedback.UseDefaultCursors = false);
        receiver.Setup(b => b.OnQueryContinueDrag(glyph, query)).Callback(() => query.Action = DragAction.Cancel);
        receiver.Setup(b => b.OnLoseCapture(glyph, EventArgs.Empty));

        AssertMouseResults(behavior, glyph, handled);
        DispatchDragCallbacks(behavior, glyph, drag, feedback, query);

        receiver.VerifyAll();
        Assert.Equal(14, receiver.Invocations.Count);
        Assert.Equal(DragDropEffects.Copy, drag.Effect);
        Assert.False(feedback.UseDefaultCursors);
        Assert.Equal(DragAction.Cancel, query.Action);
    }

    // Scenario: A derived override can consume input without forwarding it to either available receiver.
    [WinFormsFact]
    public void OnMouseDown_OverrideCanConsumeWithoutForwarding()
    {
        using DesignSurface surface = new();
        using DesignerFrame frame = new(Mock.Of<ISite>());
        using BehaviorService service = new(surface, frame);
        Mock<Behavior> next = new(MockBehavior.Strict);
        Mock<Behavior> associated = new(MockBehavior.Strict);
        TestGlyph glyph = new(associated.Object);
        ConsumingBehavior behavior = new(service);
        service.PushBehavior(next.Object);
        service.PushBehavior(behavior);

        Assert.True(behavior.OnMouseDown(glyph, Button, s_location));
        Assert.Empty(next.Invocations);
        Assert.Empty(associated.Invocations);
    }

    // Scenario: A keyboard command can be intercepted or disabled, and lookup falls back if no override is returned.
    [WinFormsTheory]
    [InlineData(false, false, false, false)]
    [InlineData(true, false, false, false)]
    [InlineData(true, false, true, false)]
    [InlineData(true, false, false, true)]
    [InlineData(true, true, false, false)]
    public void FindCommand_DelegatesKeyboardCommandThroughDesignerService(
        bool callParentBehavior, bool disableCommands, bool replaceCommand, bool throwOnLookup)
    {
        using DesignSurface surface = new();
        var host = Assert.IsAssignableFrom<IDesignerHost>(surface.GetService(typeof(IDesignerHost)));
        using MenuCommandService menuService = new(surface);
        host.AddService(typeof(IMenuCommandService), menuService);
        using DesignerFrame frame = new(Mock.Of<ISite>());
        using BehaviorService service = new(surface, frame);
        var routedService = Assert.IsAssignableFrom<IMenuCommandService>(surface.GetService(typeof(IMenuCommandService)));
        CommandID commandId = MenuCommands.KeyMoveLeft;
        MenuCommand original = new(null, commandId);
        MenuCommand replacement = new(null, commandId);
        menuService.AddCommand(original);
        Mock<Behavior> next = new(MockBehavior.Strict);
        if (callParentBehavior)
        {
            next.Setup(b => b.DisableAllCommands).Returns(disableCommands);
            if (!disableCommands)
            {
                next.Setup(b => b.FindCommand(commandId)).Returns(() =>
                    throwOnLookup ? throw new InvalidOperationException() : replaceCommand ? replacement : null);
            }
        }

        service.PushBehavior(next.Object);
        service.PushBehavior(new DefaultBehavior(callParentBehavior, service));

        Assert.Same(replaceCommand ? replacement : original, routedService.FindCommand(commandId));
        Assert.Equal(!disableCommands, original.Enabled);
        next.VerifyGet(b => b.DisableAllCommands, callParentBehavior ? Times.Once() : Times.Never());
        next.Verify(
            b => b.FindCommand(commandId),
            callParentBehavior && !disableCommands ? Times.Once() : Times.Never());
        next.VerifyNoOtherCalls();
    }

    private static DragEventArgs CreateDragArgs()
        => new(null, EscapeDragKeyState, s_location.X, s_location.Y, DragDropEffects.Copy, DragDropEffects.None);

    private static QueryContinueDragEventArgs CreateQueryArgs()
        => new(keyState: EscapeDragKeyState, escapePressed: true, action: DragAction.Continue);

    private static void AssertMouseResults(Behavior behavior, Glyph? glyph, bool expected)
    {
        Assert.Equal(expected, behavior.OnMouseDoubleClick(glyph, Button, s_location));
        Assert.Equal(expected, behavior.OnMouseDown(glyph, Button, s_location));
        Assert.Equal(expected, behavior.OnMouseEnter(glyph));
        Assert.Equal(expected, behavior.OnMouseHover(glyph, s_location));
        Assert.Equal(expected, behavior.OnMouseLeave(glyph));
        Assert.Equal(expected, behavior.OnMouseMove(glyph, Button, s_location));
        Assert.Equal(expected, behavior.OnMouseUp(glyph, Button));
    }

    private static void DispatchDragCallbacks(
        Behavior behavior, Glyph? glyph, DragEventArgs drag, GiveFeedbackEventArgs feedback, QueryContinueDragEventArgs query)
    {
        behavior.OnDragEnter(glyph, drag);
        behavior.OnDragOver(glyph, drag);
        behavior.OnDragDrop(glyph, drag);
        behavior.OnDragLeave(glyph, EventArgs.Empty);
        behavior.OnGiveFeedback(glyph, feedback);
        behavior.OnQueryContinueDrag(glyph, query);
        behavior.OnLoseCapture(glyph, EventArgs.Empty);
    }

    /// <summary>
    ///  Exposes the base implementations without overriding the interaction callbacks.
    /// </summary>
    private sealed class DefaultBehavior : Behavior
    {
        public DefaultBehavior()
        {
        }

        public DefaultBehavior(bool callParentBehavior, BehaviorService? service)
            : base(callParentBehavior, service)
        {
        }
    }

    /// <summary>
    ///  Handles mouse-down directly even when configured to delegate base callbacks.
    /// </summary>
    private sealed class ConsumingBehavior(BehaviorService service) : Behavior(true, service)
    {
        /// <inheritdoc/>
        public override bool OnMouseDown(Glyph? g, MouseButtons button, Point mouseLoc) => true;
    }

    /// <summary>
    ///  Associates a behavior with a glyph without involving hit testing or painting.
    /// </summary>
    private sealed class TestGlyph(Behavior? behavior) : Glyph(behavior)
    {
        /// <inheritdoc/>
        public override Cursor? GetHitTest(Point p) => null;

        /// <inheritdoc/>
        public override void Paint(PaintEventArgs pe)
        {
        }
    }
}
