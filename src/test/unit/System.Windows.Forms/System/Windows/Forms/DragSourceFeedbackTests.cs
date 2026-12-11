// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Windows.Win32.System.Ole;
using Windows.Win32.System.SystemServices;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests the native drag-source protocol and drop-target handle lifetime without an interactive drag loop.
/// </summary>
public class DragSourceFeedbackTests
{
    public static TheoryData<bool, int, DragAction, int> DefaultActions => new()
    {
        { false, 0, DragAction.Drop, HRESULT.DRAGDROP_S_DROP.Value },
        { false, (int)(MODIFIERKEYS_FLAGS.MK_CONTROL | MODIFIERKEYS_FLAGS.MK_SHIFT), DragAction.Drop, HRESULT.DRAGDROP_S_DROP.Value },
        { false, (int)MODIFIERKEYS_FLAGS.MK_LBUTTON, DragAction.Continue, HRESULT.S_OK.Value },
        { false, (int)MODIFIERKEYS_FLAGS.MK_RBUTTON, DragAction.Continue, HRESULT.S_OK.Value },
        { false, (int)MODIFIERKEYS_FLAGS.MK_MBUTTON, DragAction.Continue, HRESULT.S_OK.Value },
        { false, (int)(MODIFIERKEYS_FLAGS.MK_LBUTTON | MODIFIERKEYS_FLAGS.MK_RBUTTON | MODIFIERKEYS_FLAGS.MK_MBUTTON | MODIFIERKEYS_FLAGS.MK_CONTROL), DragAction.Continue, HRESULT.S_OK.Value },
        { true, 0, DragAction.Cancel, HRESULT.DRAGDROP_S_CANCEL.Value },
        { true, (int)MODIFIERKEYS_FLAGS.MK_LBUTTON, DragAction.Cancel, HRESULT.DRAGDROP_S_CANCEL.Value },
        { true, (int)(MODIFIERKEYS_FLAGS.MK_RBUTTON | MODIFIERKEYS_FLAGS.MK_MBUTTON | MODIFIERKEYS_FLAGS.MK_SHIFT), DragAction.Cancel, HRESULT.DRAGDROP_S_CANCEL.Value }
    };

    [WinFormsTheory]
    [MemberData(nameof(DefaultActions))]
    public void QueryContinueDrag_DefaultAction_ForwardsKeyStateAndReturnsNativeResult(
        bool escapePressed,
        int keyState,
        DragAction expectedAction,
        int expectedResult)
    {
        // Escape cancels before button release can drop; any held drag button continues.
        using Control control = new();
        DropSource source = new(control, new DataObject(), dragImage: null, cursorOffset: default, useDefaultDragImage: false);
        int calls = 0;
        control.QueryContinueDrag += (sender, e) =>
        {
            Assert.Same(control, sender);
            Assert.Equal(keyState, e.KeyState);
            Assert.Equal(escapePressed, e.EscapePressed);
            Assert.Equal(expectedAction, e.Action);
            calls++;
        };

        Assert.Equal((HRESULT)expectedResult, source.QueryContinueDrag(escapePressed, (MODIFIERKEYS_FLAGS)keyState));
        Assert.Equal(1, calls);
        Assert.False(control.IsHandleCreated);
    }

    public static TheoryData<bool, int, DragAction, DragAction, int> OverriddenActions => new()
    {
        { false, (int)MODIFIERKEYS_FLAGS.MK_LBUTTON, DragAction.Continue, DragAction.Cancel, HRESULT.DRAGDROP_S_CANCEL.Value },
        { false, (int)MODIFIERKEYS_FLAGS.MK_LBUTTON, DragAction.Continue, DragAction.Drop, HRESULT.DRAGDROP_S_DROP.Value },
        { false, 0, DragAction.Drop, DragAction.Continue, HRESULT.S_OK.Value },
        { false, 0, DragAction.Drop, DragAction.Cancel, HRESULT.DRAGDROP_S_CANCEL.Value },
        { true, (int)MODIFIERKEYS_FLAGS.MK_LBUTTON, DragAction.Cancel, DragAction.Continue, HRESULT.S_OK.Value },
        { true, 0, DragAction.Cancel, DragAction.Drop, HRESULT.DRAGDROP_S_DROP.Value }
    };

    [WinFormsTheory]
    [MemberData(nameof(OverriddenActions))]
    public void QueryContinueDrag_HandlerOverridesDefaultAction_ReturnsHandlerResult(
        bool escapePressed,
        int keyState,
        DragAction defaultAction,
        DragAction overrideAction,
        int expectedResult)
    {
        // An application's decision replaces every default action, including Escape cancellation.
        using Control control = new();
        DropSource source = new(control, new DataObject(), dragImage: null, cursorOffset: default, useDefaultDragImage: false);
        int calls = 0;
        QueryContinueDragEventHandler handler = (sender, e) =>
        {
            Assert.Same(control, sender);
            Assert.Equal(defaultAction, e.Action);
            e.Action = overrideAction;
            calls++;
        };
        control.QueryContinueDrag += handler;

        Assert.Equal((HRESULT)expectedResult, source.QueryContinueDrag(escapePressed, (MODIFIERKEYS_FLAGS)keyState));
        Assert.Equal(1, calls);
        control.QueryContinueDrag -= handler;
        Assert.Equal(HRESULT.DRAGDROP_S_DROP, source.QueryContinueDrag(false, 0));
        Assert.Equal(1, calls);
    }

    [WinFormsTheory]
    [InlineData(DragDropEffects.None)]
    [InlineData(DragDropEffects.Copy)]
    [InlineData(DragDropEffects.Move)]
    [InlineData(DragDropEffects.Link)]
    [InlineData(DragDropEffects.Copy | DragDropEffects.Move)]
    [InlineData(DragDropEffects.Scroll)]
    public void GiveFeedback_CursorChoice_ReturnsNativeResultWithoutRetainingPreviousChoice(DragDropEffects effect)
    {
        // Custom cursor handling suppresses OLE defaults only for the current feedback callback.
        using Control control = new();
        DropSource source = new(control, new DataObject(), dragImage: null, cursorOffset: default, useDefaultDragImage: false);
        Assert.Equal(HRESULT.DRAGDROP_S_USEDEFAULTCURSORS, source.GiveFeedback((DROPEFFECT)effect));

        bool useDefaultCursors = false;
        DragDropEffects expectedEffect = effect;
        int calls = 0;
        GiveFeedbackEventHandler handler = (sender, e) =>
        {
            Assert.Same(control, sender);
            Assert.Equal(expectedEffect, e.Effect);
            Assert.True(e.UseDefaultCursors);
            e.UseDefaultCursors = useDefaultCursors;
            calls++;
        };
        control.GiveFeedback += handler;

        Assert.Equal(HRESULT.S_OK, source.GiveFeedback((DROPEFFECT)effect));
        useDefaultCursors = true;
        expectedEffect = effect == DragDropEffects.Move ? DragDropEffects.Copy : DragDropEffects.Move;
        Assert.Equal(HRESULT.DRAGDROP_S_USEDEFAULTCURSORS, source.GiveFeedback((DROPEFFECT)expectedEffect));
        Assert.Equal(2, calls);
        control.GiveFeedback -= handler;
        Assert.Equal(HRESULT.DRAGDROP_S_USEDEFAULTCURSORS, source.GiveFeedback((DROPEFFECT)effect));
        Assert.Equal(2, calls);
        Assert.False(control.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AllowDrop_HandleLifetime_RevokesTargetBeforeWindowDestruction(bool recreateHandle)
    {
        // Each live HWND is registered, and teardown revokes it before Windows destroys the window.
        using DropTargetLifetimeControl control = new() { AllowDrop = true };
        Assert.NotEqual(IntPtr.Zero, control.Handle);
        Assert.Equal(HRESULT.DRAGDROP_E_ALREADYREGISTERED, PInvokeCore.RegisterDragDrop(control, new DropTarget(control)));

        if (recreateHandle)
        {
            control.RecreateWindow();
            Assert.True(control.IsHandleCreated);
            Assert.Single(control.RevocationResults);
            Assert.Equal(HRESULT.DRAGDROP_E_ALREADYREGISTERED, PInvokeCore.RegisterDragDrop(control, new DropTarget(control)));
            Assert.True(control.AllowDrop);
        }

        control.Dispose();

        Assert.Equal(recreateHandle ? 2 : 1, control.RevocationResults.Count);
        Assert.All(control.RevocationResults, result =>
        {
            Assert.True(result.WindowExists);
            Assert.Equal(HRESULT.DRAGDROP_E_NOTREGISTERED, result.Result);
        });
        Assert.False(control.IsHandleCreated);
    }

    /// <summary>
    ///  Observes native revocation after managed teardown but before destruction invalidates the HWND.
    /// </summary>
    private class DropTargetLifetimeControl : Control
    {
        public List<(bool WindowExists, HRESULT Result)> RevocationResults { get; } = [];

        public void RecreateWindow() => RecreateHandle();

        protected override void OnHandleDestroyed(EventArgs e)
        {
            base.OnHandleDestroyed(e);
            RevocationResults.Add((PInvoke.IsWindow(HWND), PInvokeCore.RevokeDragDrop(this)));
        }
    }
}
