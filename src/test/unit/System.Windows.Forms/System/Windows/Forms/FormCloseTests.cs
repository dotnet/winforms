// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests the close lifecycle of forms without owners: closing notifications, cancellation and disposal.
/// </summary>
public class FormCloseTests
{
    /// <summary>
    ///  Ways to ask a modeless form to close.
    /// </summary>
    public enum CloseTrigger
    {
        CloseMethod,
        SystemCloseCommand,
        WindowCloseMessage
    }

    [WinFormsTheory]
    [InlineData(CloseTrigger.CloseMethod, CloseReason.UserClosing)]
    [InlineData(CloseTrigger.SystemCloseCommand, CloseReason.UserClosing)]
    [InlineData(CloseTrigger.WindowCloseMessage, CloseReason.TaskManagerClosing)]
    public void Form_Close_HandleCreated_RaisesClosingAndClosedEventsOnceThenDisposes(CloseTrigger trigger, CloseReason expectedReason)
    {
        // A modeless form with a window raises the legacy and modern closing events with the
        // close reason, then the legacy and modern closed events, and is finally disposed.
        // The form is still alive while the handlers run, and closing it again raises no further
        // closing or closed notifications.
        using Form form = new();
        HWND handle = (HWND)form.Handle;
        Assert.False(form.Visible);
        List<object?> senders = [];
        List<string> events = TrackCloseEvents(form, senders);
        bool aliveInFormClosing = false;
        bool aliveInFormClosed = false;
        form.FormClosing += (_, _) => aliveInFormClosing = !form.IsDisposed && form.IsHandleCreated;
        form.FormClosed += (_, _) => aliveInFormClosed = !form.IsDisposed && form.IsHandleCreated;

        switch (trigger)
        {
            case CloseTrigger.CloseMethod:
                form.Close();
                break;
            case CloseTrigger.SystemCloseCommand:
                PInvokeCore.SendMessage(form, PInvokeCore.WM_SYSCOMMAND, (WPARAM)PInvoke.SC_CLOSE);
                break;
            case CloseTrigger.WindowCloseMessage:
                PInvokeCore.SendMessage(form, PInvokeCore.WM_CLOSE);
                break;
        }

        Assert.Equal(
            [
                $"Closing:{expectedReason}:False",
                $"FormClosing:{expectedReason}:False",
                $"Closed:{expectedReason}",
                $"FormClosed:{expectedReason}",
                "Disposed"
            ],
            events);
        Assert.All(senders, sender => Assert.Same(form, sender));
        Assert.True(aliveInFormClosing);
        Assert.True(aliveInFormClosed);
        Assert.True(form.IsDisposed);
        Assert.False(form.IsHandleCreated);
        Assert.False((bool)PInvoke.IsWindow(handle));

        form.Close();

        Assert.Equal(4, events.Count(e => e != "Disposed"));
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Form_Close_Canceled_LeavesFormAliveAndLaterCloseSucceeds(bool cancelInLegacyClosing)
    {
        // Canceling a close, either in FormClosing or in the legacy Closing event (whose decision
        // FormClosing then observes), keeps the same window and suppresses the closed events and
        // disposal. A later close starts with fresh, uncanceled arguments and completes.
        using Form form = new();
        HWND handle = (HWND)form.Handle;
        List<object?> senders = [];
        List<string> events = TrackCloseEvents(form, senders);
        bool cancel = true;
        if (cancelInLegacyClosing)
        {
#pragma warning disable WFDEV004 // Type or member is obsolete - compat
            form.Closing += (_, e) => e.Cancel |= cancel;
#pragma warning restore WFDEV004
        }
        else
        {
            form.FormClosing += (_, e) => e.Cancel |= cancel;
        }

        form.Close();

        Assert.Equal(["Closing:UserClosing:False", $"FormClosing:UserClosing:{cancelInLegacyClosing}"], events);
        Assert.False(form.IsDisposed);
        Assert.True(form.IsHandleCreated);
        Assert.Equal(handle, (HWND)form.Handle);
        Assert.True((bool)PInvoke.IsWindow(handle));

        events.Clear();
        cancel = false;
        form.Close();

        Assert.Equal(
            [
                "Closing:UserClosing:False",
                "FormClosing:UserClosing:False",
                "Closed:UserClosing",
                "FormClosed:UserClosing",
                "Disposed"
            ],
            events);
        Assert.All(senders, sender => Assert.Same(form, sender));
        Assert.True(form.IsDisposed);
        Assert.False((bool)PInvoke.IsWindow(handle));
    }

    [WinFormsFact]
    public void Form_Close_FormClosingClearsLegacyCancellation_ClosesForm()
    {
        // The legacy Closing event runs first, but FormClosing has the final say: clearing the
        // cancellation requested by a legacy handler lets the close complete.
        using Form form = new();
        _ = form.Handle;
        List<string> events = TrackCloseEvents(form, senders: []);
#pragma warning disable WFDEV004 // Type or member is obsolete - compat
        form.Closing += (_, e) => e.Cancel = true;
#pragma warning restore WFDEV004
        form.FormClosing += (_, e) => e.Cancel = false;

        form.Close();

        Assert.Equal(
            [
                "Closing:UserClosing:False",
                "FormClosing:UserClosing:True",
                "Closed:UserClosing",
                "FormClosed:UserClosing",
                "Disposed"
            ],
            events);
        Assert.True(form.IsDisposed);
    }

    [WinFormsFact]
    public void Form_Close_WithoutHandle_DisposesWithoutClosingEvents()
    {
        // A form that never created its window is simply disposed: there is nothing to cancel,
        // so neither the closing nor the closed events are raised.
        using Form form = new();
        List<string> events = TrackCloseEvents(form, senders: []);

        form.Close();

        Assert.Equal(["Disposed"], events);
        Assert.True(form.IsDisposed);
        Assert.False(form.IsHandleCreated);
    }

    [WinFormsFact]
    public void Form_Close_WhileCreatingHandle_ThrowsAndKeepsForm()
    {
        // Closing a form from inside its own window creation is rejected; the form keeps the
        // window it just created and no closing events are raised.
        using Form form = new();
        List<string> events = TrackCloseEvents(form, senders: []);
        Exception? exception = null;
        form.HandleCreated += (_, _) => exception = Record.Exception(form.Close);

        _ = form.Handle;

        Assert.IsType<InvalidOperationException>(exception);
        Assert.Empty(events);
        Assert.False(form.IsDisposed);
        Assert.True(form.IsHandleCreated);
    }

    // Records the close notifications in the order they are raised, with each closing event's
    // reason and the cancellation value it received, followed by disposal.
    private static List<string> TrackCloseEvents(Form form, List<object?> senders)
    {
        List<string> events = [];
#pragma warning disable WFDEV004 // Type or member is obsolete - compat
        form.Closing += (sender, e) =>
        {
            senders.Add(sender);
            events.Add($"Closing:{((FormClosingEventArgs)e).CloseReason}:{e.Cancel}");
        };
        form.Closed += (sender, e) =>
        {
            senders.Add(sender);
            events.Add($"Closed:{((FormClosedEventArgs)e).CloseReason}");
        };
#pragma warning restore WFDEV004
        form.FormClosing += (sender, e) =>
        {
            senders.Add(sender);
            events.Add($"FormClosing:{e.CloseReason}:{e.Cancel}");
        };
        form.FormClosed += (sender, e) =>
        {
            senders.Add(sender);
            events.Add($"FormClosed:{e.CloseReason}");
        };
        form.Disposed += (_, _) => events.Add("Disposed");

        return events;
    }
}
